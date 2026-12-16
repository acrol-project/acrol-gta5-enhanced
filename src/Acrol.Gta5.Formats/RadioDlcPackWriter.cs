using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>A stretch of a stream during which a track title and artist are shown.</summary>
    public sealed class RadioCue
    {
        public RadioCue(int startMs, int endMs, string title, string artist)
        {
            if (startMs < 0 || endMs <= startMs) throw new ArgumentException("A cue must end after it starts.");
            StartMs = startMs;
            EndMs = endMs;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Artist = artist ?? throw new ArgumentNullException(nameof(artist));
        }

        public int StartMs { get; }
        public int EndMs { get; }
        public string Title { get; }
        public string Artist { get; }
    }

    /// <summary>One pre-mixed stereo stream. The game plays it from start to end.</summary>
    public sealed class RadioStream
    {
        private readonly Func<(short[] Left, short[] Right)> _load;

        public RadioStream(string name, int sampleRate, short[] left, short[] right)
            : this(name, sampleRate, (left ?? throw new ArgumentNullException(nameof(left))).Length, () => (left, right))
        {
            if (right == null) throw new ArgumentNullException(nameof(right));
            if (left.Length != right.Length) throw new ArgumentException("Both channels must have the same length.");
        }

        /// <summary>A stream whose sound is fetched only while it is being written, so that a large pack never sits in memory.</summary>
        /// <param name="frames">Samples per channel. <paramref name="load"/> must return exactly this many.</param>
        public RadioStream(string name, int sampleRate, int frames, Func<(short[] Left, short[] Right)> load)
        {
            Name = RadioDlcPackWriter.CheckName(name, nameof(name));
            SampleRate = sampleRate;
            Frames = frames;
            _load = load ?? throw new ArgumentNullException(nameof(load));
        }

        public string Name { get; }
        public int SampleRate { get; }
        public int Frames { get; }
        public List<RadioCue> Cues { get; } = new List<RadioCue>();
        public int DurationMs => (int)((long)Frames * 1000 / SampleRate);

        internal (short[] Left, short[] Right) Load()
        {
            (short[] left, short[] right) = _load();
            if (left.Length != Frames || right.Length != Frames) throw new InvalidOperationException($"Stream '{Name}' does not have the announced length.");
            return (left, right);
        }

        /// <summary>Start of the opening stretch a DJ may talk over. The game's own songs never start it at zero.</summary>
        public int DjIntroStartMs { get; set; } = 1000;

        /// <summary>End of the opening stretch a DJ may talk over, counted from the start. Null: no DJ markers at the start.</summary>
        public int? DjIntroEndMs { get; set; }

        /// <summary>Start of the closing stretch a DJ may talk over. Null: no DJ markers at the end.</summary>
        public int? DjOutroStartMs { get; set; }

        /// <summary>End of the closing stretch. Null: the end of the stream.</summary>
        public int? DjOutroEndMs { get; set; }
    }

    /// <summary>What a DJ line is for. Each kind has its own voice and bank, as on base-game stations.</summary>
    public enum RadioDjBank
    {
        /// <summary>Introduces a song. The context is the song's stream name.</summary>
        Intro,
        /// <summary>Fits anywhere. The context is "general".</summary>
        General,
        /// <summary>Time of day. The context is "morning" or "evening".</summary>
        Time,
        /// <summary>Announces what comes next. The context is "to_ad" or "to_news".</summary>
        To
    }

    /// <summary>A mono clip the game may play over the start or end of a song.</summary>
    public sealed class RadioDjLine
    {
        public RadioDjLine(RadioDjBank bank, string context, int sampleRate, short[] samples)
        {
            Bank = bank;
            Context = RadioDlcPackWriter.CheckName(context, nameof(context)).ToLowerInvariant();
            SampleRate = sampleRate;
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
        }

        public RadioDjBank Bank { get; }
        public string Context { get; }
        public int SampleRate { get; }
        public short[] Samples { get; }
        public int DurationMs => (int)(Samples.LongLength * 1000 / SampleRate);
    }

    /// <summary>DJ lines that already exist in a bank outside this pack, for example one shipped with the game.</summary>
    public sealed class RadioExternalDjLines
    {
        public RadioExternalDjLines(RadioDjBank bank, string context, string bankPath, IReadOnlyList<int> clipMs)
        {
            Bank = bank;
            Context = RadioDlcPackWriter.CheckName(context, nameof(context)).ToLowerInvariant();
            BankPath = bankPath ?? throw new ArgumentNullException(nameof(bankPath));
            ClipMs = clipMs ?? throw new ArgumentNullException(nameof(clipMs));
        }

        public RadioDjBank Bank { get; }
        public string Context { get; }

        /// <summary>Wave pack, backslash, file name.</summary>
        public string BankPath { get; }
        public IReadOnlyList<int> ClipMs { get; }
    }

    public sealed class RadioStation
    {
        public RadioStation(string entryName, string slotName, string displayName, int wheelOrder)
        {
            EntryName = RadioDlcPackWriter.CheckName(entryName, nameof(entryName));
            SlotName = RadioDlcPackWriter.CheckName(slotName, nameof(slotName));
            if (slotName.Length > 31) throw new ArgumentException("A slot name can have at most 31 characters.", nameof(slotName));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            WheelOrder = wheelOrder;
        }

        /// <summary>Name of the station's entry in the radio data. Unique across all loaded packs.</summary>
        public string EntryName { get; }

        /// <summary>Name the HUD file uses to place the station on the wheel and pick its icon.</summary>
        public string SlotName { get; }

        public string DisplayName { get; }
        public int WheelOrder { get; }

        /// <summary>Behaviour flags. The default is the value found in working add-on stations.</summary>
        public uint Flags { get; set; } = 0xAAA809AA;

        public List<RadioTrackList> TrackLists { get; } = new List<RadioTrackList>();

        /// <summary>Hashes of track lists defined outside this pack, for example a list shipped with the game.</summary>
        public List<uint> ExternalTrackLists { get; } = new List<uint>();

        /// <summary>Lines the DJ speaks over songs that have DJ markers.</summary>
        public List<RadioDjLine> DjLines { get; } = new List<RadioDjLine>();

        /// <summary>Lines taken from banks outside this pack.</summary>
        public List<RadioExternalDjLines> ExternalDjLines { get; } = new List<RadioExternalDjLines>();

        /// <summary>Adds a track list and returns it.</summary>
        public RadioTrackList AddList(string suffix, RadioTrackCategory category)
        {
            var list = new RadioTrackList(suffix, category);
            TrackLists.Add(list);
            return list;
        }
    }

    /// <summary>What a track list holds. The game picks from each kind by its own rules.</summary>
    public enum RadioTrackCategory : byte
    {
        Adverts = 0,
        Idents = 1,
        Music = 2,
        DjSolo = 5
    }

    /// <summary>A set of streams of one kind belonging to a station.</summary>
    public sealed class RadioTrackList
    {
        public RadioTrackList(string suffix, RadioTrackCategory category)
        {
            Suffix = RadioDlcPackWriter.CheckName(suffix, nameof(suffix));
            Category = category;
        }

        /// <summary>Added to the station's entry name to name the list, for example "music".</summary>
        public string Suffix { get; }
        public RadioTrackCategory Category { get; }
        public List<RadioStream> Streams { get; } = new List<RadioStream>();
    }

    /// <summary>
    /// Builds a complete add-on radio pack (dlc.rpf) made of pre-mixed streams.
    /// The layout follows what we observed in a working pack; see docs/native-findings.md.
    /// </summary>
    public sealed class RadioDlcPackWriter
    {
        private const string StationListName = "radio_stations_dlc";
        private const uint StreamCategory = 0x45EB536F;   // sound category used by working radio streams
        private const short PanLeft = 307;
        private const short PanRight = 53;
        private const int NoTrackId = 1;

        private static readonly string[] Languages =
        {
            "american", "chinese", "chinesesimp", "french", "german", "italian", "japanese",
            "korean", "mexican", "polish", "portuguese", "russian", "spanish"
        };

        private readonly string _pack;

        public RadioDlcPackWriter(string packName)
        {
            _pack = CheckName(packName, nameof(packName)).ToLowerInvariant();
        }

        public List<RadioStation> Stations { get; } = new List<RadioStation>();

        /// <summary>
        /// Lines that replace those of a station outside this pack, by that station's stored name. The speech table
        /// of a later pack can redefine lines, as several of the game's own packs do. The game's files stay untouched.
        /// </summary>
        public Dictionary<string, List<RadioDjLine>> ReplacedDjLines { get; } = new Dictionary<string, List<RadioDjLine>>();

        /// <summary>First number used for track text. Must not collide with numbers used by the game or other packs.</summary>
        public int FirstTextId { get; set; } = 31000;

        /// <summary>
        /// A complete replacement for the game's HUD textures (hud.ytd), which hold the wheel icons, as a resource with header.
        /// Null leaves the HUD alone.
        /// </summary>
        public byte[]? HudTextures { get; set; }

        private string WavePack => "dlc_" + _pack;

        public void WriteToFile(string path)
        {
            using (FileStream fs = File.Create(path)) Write(fs);
        }

        public void Write(Stream output)
        {
            if (Stations.Count == 0) throw new InvalidOperationException("The pack has no station.");
            List<RadioStream> streams = AllStreams().ToList();
            if (Stations.Any(s => s.TrackLists.Count == 0) || Stations.SelectMany(s => s.TrackLists).Any(l => l.Streams.Count == 0))
                throw new InvalidOperationException("Every station needs at least one track list, and every track list at least one stream.");
            if (Stations.Any(s => s.TrackLists.Select(l => l.Suffix.ToLowerInvariant()).Distinct().Count() != s.TrackLists.Count))
                throw new InvalidOperationException("Track list suffixes must be unique in a station.");
            if (streams.Select(s => s.Name.ToLowerInvariant()).Distinct().Count() != streams.Count) throw new InvalidOperationException("Stream names must be unique in a pack.");

            foreach (RadioStation s in Stations)
            foreach (RadioDjLine line in s.DjLines.Where(l => l.Bank == RadioDjBank.Intro))
                if (!s.TrackLists.SelectMany(l => l.Streams).Any(x => string.Equals(x.Name, line.Context, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"Station '{s.EntryName}' has an intro line for '{line.Context}', which is not one of its songs.");

            // Give every cue a text number.
            var cueIds = new Dictionary<RadioCue, int>();
            int nextId = FirstTextId;
            foreach (RadioCue cue in streams.SelectMany(s => s.Cues)) cueIds[cue] = nextId++;

            var rpf = new Rpf7Writer();
            rpf.AddFile("content.xml", Utf8(ContentXml()));
            rpf.AddFile("setup2.xml", Utf8(SetupXml()));
            rpf.AddFile("common/data/dlctext.meta", Utf8(TextMetaXml()));
            rpf.AddFile($"x64/audio/{_pack}_game.dat151.rel", GameData(cueIds));
            rpf.AddFile($"x64/audio/{_pack}_sounds.dat54.rel", SoundData());

            foreach (RadioStream stream in streams)
            {
                List<AwcMarker> markers = Markers(stream, cueIds);
                rpf.AddFile($"x64/audio/sfx/{WavePack}/{stream.Name.ToLowerInvariant()}.awc", AwcStreamWriter.ComputeLength(2, stream.Frames, markers.Count), target =>
                {
                    (short[] left, short[] right) = stream.Load();
                    new AwcStreamWriter(new[] { new AwcChannel(stream.Name + "_left", left), new AwcChannel(stream.Name + "_right", right) }, stream.SampleRate, markers).Write(target);
                });
            }

            if (HasDjLines) AddDjSpeech(rpf);

            byte[] lang = LanguageArchive(cueIds);
            foreach (string language in Languages) rpf.AddFile($"x64/data/lang/{language}dlc.rpf", lang);

            if (HudTextures != null)
            {
                var hud = new Rpf7Writer();
                hud.AddResource("hud.ytd", HudTextures);
                rpf.AddFile($"x64/data/cdimages/{_pack}_hud.rpf", hud.ToArray());
            }

            rpf.Write(output);
        }

        private bool HasDjLines => ReplacedDjLines.Count > 0 || Stations.Any(s => s.DjLines.Count > 0 || s.ExternalDjLines.Count > 0);

        /// <summary>Adds one bank of clips per station and kind of line, and the speech table that describes them.</summary>
        private void AddDjSpeech(Rpf7Writer rpf)
        {
            var table = new SpeechTable();
            // The voice follows the name stored in the station's settings, as on base-game stations.
            var sources = Stations.Select(s => (Voice: s.SlotName, File: s.EntryName, Lines: s.DjLines))
                .Concat(ReplacedDjLines.Select(r => (Voice: CheckName(r.Key, nameof(ReplacedDjLines)), File: "replaced_" + r.Key, Lines: r.Value)));
            foreach (var source in sources)
            foreach (IGrouping<RadioDjBank, RadioDjLine> bank in source.Lines.GroupBy(l => l.Bank))
            {
                string kind = bank.Key.ToString().ToLowerInvariant();
                string file = $"{source.File}_{kind}".ToLowerInvariant();
                var clips = new List<AwcClip>();
                foreach (IGrouping<string, RadioDjLine> context in bank.GroupBy(l => l.Context))
                {
                    List<RadioDjLine> lines = context.ToList();
                    for (int i = 0; i < lines.Count; i++)
                        clips.Add(new AwcClip($"{context.Key}_{i + 1:00}", lines[i].SampleRate, lines[i].Samples));
                    table.Add($"dj_{source.Voice}_{kind}", context.Key, WavePack + "\\" + file, lines.Select(l => l.DurationMs).ToList());
                }
                rpf.AddFile($"x64/audio/sfx/{WavePack}/{file}.awc", new AwcBankWriter(clips).ToArray());
            }
            foreach (RadioStation s in Stations)
            foreach (RadioExternalDjLines lines in s.ExternalDjLines)
                table.Add($"dj_{s.SlotName}_{lines.Bank.ToString().ToLowerInvariant()}", lines.Context, lines.BankPath, lines.ClipMs);
            rpf.AddFile($"x64/audio/{_pack}_speech.dat4.rel", table.ToArray());
        }

        private string StreamSound(RadioStream s) => $"{WavePack}_{s.Name}";
        private static List<AwcMarker> Markers(RadioStream stream, Dictionary<RadioCue, int> cueIds)
        {
            uint At(int ms) => (uint)((long)ms * stream.SampleRate / 1000);
            var markers = Timeline(stream, cueIds).Select(p => new AwcMarker("trackid", p.Id, At(p.Ms))).ToList();

            // Same marker and value names as the game's own songs.
            if (stream.DjIntroEndMs is int introEnd)
            {
                markers.Add(AwcMarker.Word("dj", "intro_start", At(stream.DjIntroStartMs)));
                markers.Add(AwcMarker.Word("dj", "intro_end", At(introEnd)));
            }
            if (stream.DjOutroStartMs is int outroStart)
            {
                markers.Add(AwcMarker.Word("dj", "outro_start", At(outroStart)));
                markers.Add(AwcMarker.Word("dj", "outro_end", At(stream.DjOutroEndMs ?? stream.DurationMs)));
            }
            return markers;
        }

        private static string TrackList(RadioStation s, RadioTrackList list) => $"{s.EntryName}_{list.Suffix}";
        private IEnumerable<RadioStream> AllStreams() => Stations.SelectMany(s => s.TrackLists).SelectMany(l => l.Streams);

        /// <summary>Text numbers over time: the cue's number while it plays, "no track" otherwise.</summary>
        private static List<(int Ms, int Id)> Timeline(RadioStream stream, Dictionary<RadioCue, int> cueIds)
        {
            var points = new List<(int Ms, int Id)>();
            int position = 0;
            foreach (RadioCue cue in stream.Cues.OrderBy(c => c.StartMs))
            {
                if (cue.StartMs < position) throw new InvalidOperationException($"Cues overlap in stream '{stream.Name}'.");
                if (cue.StartMs > position || points.Count == 0 && cue.StartMs > 0) points.Add((position, NoTrackId));
                points.Add((cue.StartMs, cueIds[cue]));
                position = cue.EndMs;
            }
            if (position < stream.DurationMs || points.Count == 0) points.Add((position, NoTrackId));
            return points;
        }

        private byte[] GameData(Dictionary<RadioCue, int> cueIds)
        {
            var rel = new RelWriter(RelWriter.GameVersion);

            // Station list: the game looks for this name in every pack it loads.
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(0x00000018u);
                w.Write(Stations.Count);
                foreach (RadioStation s in Stations) w.Write(Joaat.Hash(s.EntryName));
                var item = new RelItem(StationListName, ms.ToArray());
                for (int i = 0; i < Stations.Count; i++) item.HashOffsets.Add(8 + 4 * i);
                rel.Add(item);
            }

            foreach (RadioStation s in Stations)
            {
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(0x00002219u);
                    w.Write(s.Flags);
                    w.Write(s.WheelOrder);
                    w.Write(0u);
                    w.Write((ushort)1);
                    byte[] name = new byte[32];
                    Encoding.ASCII.GetBytes(s.SlotName, 0, s.SlotName.Length, name, 0);
                    w.Write(name);
                    w.Write((ushort)0);
                    w.Write(s.TrackLists.Count + s.ExternalTrackLists.Count);
                    foreach (RadioTrackList list in s.TrackLists) w.Write(Joaat.Hash(TrackList(s, list)));
                    foreach (uint external in s.ExternalTrackLists) w.Write(external);
                    var item = new RelItem(s.EntryName, ms.ToArray());
                    for (int i = 0; i < s.TrackLists.Count + s.ExternalTrackLists.Count; i++) item.HashOffsets.Add(56 + 4 * i);
                    rel.Add(item);
                }
            }

            foreach (RadioStation s in Stations)
            foreach (RadioTrackList list in s.TrackLists)
            {
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(0x00005F1Au);
                    w.Write(0xAAAAAAA0u);                       // flags
                    byte[] settings = new byte[60];             // as in working track lists
                    settings[0] = (byte)list.Category;
                    settings[9] = 10;
                    w.Write(settings);
                    w.Write(list.Streams.Count);
                    foreach (RadioStream stream in list.Streams)
                    {
                        w.Write(0u);
                        w.Write(Joaat.Hash(StreamSound(stream)));
                    }
                    rel.Add(new RelItem(TrackList(s, list), ms.ToArray()));
                }
            }

            foreach (RadioStream stream in AllStreams())
            {
                List<(int Ms, int Id)> timeline = Timeline(stream, cueIds);
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(0x00003372u);
                    w.Write(timeline.Count);
                    foreach ((int pointMs, int id) in timeline)
                    {
                        w.Write(pointMs);
                        w.Write(id);
                    }
                    // The game's own data names this entry after the hash of the stream's sound.
                    string name = "rtt_" + Joaat.Hash(StreamSound(stream)).ToString("X8", CultureInfo.InvariantCulture);
                    rel.Add(new RelItem(name, ms.ToArray()));
                }
            }

            return rel.ToArray();
        }

        private byte[] SoundData()
        {
            var rel = new RelWriter(RelWriter.SoundsVersion);
            foreach (RadioStream stream in AllStreams())
            {
                string sound = StreamSound(stream);
                string container = WavePack + "\\" + stream.Name.ToLowerInvariant();
                string left = $"{sound}_{stream.Name}_left";
                string right = $"{sound}_{stream.Name}_right";
                rel.AddPackName(container);

                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write((byte)0x08);                        // streaming sound
                    w.Write(0x0180C001u);                       // which optional fields follow
                    w.Write(0xAA90AAAAu);                       // flags
                    w.Write((short)0);                          // doppler factor
                    w.Write(StreamCategory);
                    w.Write((byte)0);                           // speaker mask
                    w.Write((byte)1);                           // effect route
                    w.Write(stream.DurationMs);
                    w.Write((byte)2);
                    w.Write(Joaat.Hash(left));
                    w.Write(Joaat.Hash(right));
                    var item = new RelItem(sound, ms.ToArray());
                    item.HashOffsets.Add(22);
                    item.HashOffsets.Add(26);
                    rel.Add(item);
                }

                rel.Add(SimpleSound(left, PanLeft, container, stream.Name + "_left"));
                rel.Add(SimpleSound(right, PanRight, container, stream.Name + "_right"));
            }
            return rel.ToArray();
        }

        private static RelItem SimpleSound(string name, short pan, string container, string wave)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)0x0C);                            // simple sound
                w.Write(0x00800040u);                           // which optional fields follow
                w.Write(pan);
                w.Write((byte)0);                               // speaker mask
                w.Write(Joaat.Hash(container));
                w.Write(AwcStreamWriter.WaveId(wave));
                w.Write((byte)0);                               // wave slot
                var item = new RelItem(name, ms.ToArray());
                item.PackOffsets.Add(8);
                return item;
            }
        }

        private byte[] LanguageArchive(Dictionary<RadioCue, int> cueIds)
        {
            var global = new Gxt2Writer();
            foreach (RadioStation s in Stations)
            {
                global.Add(s.SlotName, s.DisplayName);
                if (!string.Equals(s.EntryName, s.SlotName, StringComparison.OrdinalIgnoreCase)) global.Add(s.EntryName, s.DisplayName);
            }

            // Track text goes in the global table. A pack's own trackid.gxt2 is ignored when another
            // add-on pack also carries one (observed in the game), while every pack's global table is read.
            foreach (KeyValuePair<RadioCue, int> cue in cueIds)
            {
                string id = cue.Value.ToString(CultureInfo.InvariantCulture);
                global.Add(id + "S", cue.Key.Title);
                global.Add(id + "A", cue.Key.Artist);
            }

            var rpf = new Rpf7Writer();
            rpf.AddFile("global.gxt2", global.ToArray());
            return rpf.ToArray();
        }

        private string ContentXml()
        {
            var files = new List<string>
            {
                $"{_pack}:/common/data/dlctext.meta|TEXTFILE_METAFILE|true",
                $"{_pack}:/%PLATFORM%/audio/{_pack}_game.dat|AUDIO_GAMEDATA|false",
                $"{_pack}:/%PLATFORM%/audio/{_pack}_sounds.dat|AUDIO_SOUNDDATA|false",
                $"{_pack}:/%PLATFORM%/audio/sfx/{WavePack}|AUDIO_WAVEPACK|false"
            };
            if (HasDjLines) files.Insert(3, $"{_pack}:/%PLATFORM%/audio/{_pack}_speech.dat|AUDIO_SPEECHDATA|false");
            // "overlay": its files take the place of files with the same name.
            if (HudTextures != null) files.Add($"{_pack}:/%PLATFORM%/data/cdimages/{_pack}_hud.rpf|RPF_FILE|true|true");
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<CDataFileMgr__ContentsOfDataFileXml>\n  <disabledFiles />\n  <includedXmlFiles />\n  <dataFiles>\n");
            foreach (string f in files)
            {
                string[] p = f.Split('|');
                sb.Append("    <Item>\n")
                  .Append($"      <filename>{p[0]}</filename>\n")
                  .Append($"      <fileType>{p[1]}</fileType>\n")
                  .Append($"      <overlay value=\"{(p.Length > 3 ? p[3] : "false")}\" />\n      <disabled value=\"true\" />\n")
                  .Append($"      <persistent value=\"{p[2]}\" />\n")
                  .Append("    </Item>\n");
            }
            sb.Append("  </dataFiles>\n  <contentChangeSets>\n    <Item>\n")
              .Append($"      <changeSetName>{ChangeSet}</changeSetName>\n      <filesToEnable>\n");
            foreach (string f in files) sb.Append($"        <Item>{f.Split('|')[0]}</Item>\n");
            sb.Append("      </filesToEnable>\n    </Item>\n  </contentChangeSets>\n  <patchFiles />\n</CDataFileMgr__ContentsOfDataFileXml>\n");
            return sb.ToString();
        }

        private string ChangeSet => _pack.ToUpperInvariant() + "_AUTOGEN";

        private string SetupXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<SSetupData>\n"
                + $"  <deviceName>{_pack}</deviceName>\n"
                + "  <datFile>content.xml</datFile>\n"
                + "  <timeStamp>01/01/2026 00:00:00</timeStamp>\n"
                + $"  <nameHash>{_pack}</nameHash>\n"
                + "  <contentChangeSets />\n  <contentChangeSetGroups>\n    <Item>\n      <NameHash>GROUP_STARTUP</NameHash>\n      <ContentChangeSets>\n"
                + $"        <Item>{ChangeSet}</Item>\n"
                + "      </ContentChangeSets>\n    </Item>\n  </contentChangeSetGroups>\n  <startupScript />\n  <scriptCallstackSize value=\"0\" />\n"
                + "  <type>EXTRACONTENT_COMPAT_PACK</type>\n  <order value=\"50\" />\n  <minorOrder value=\"0\" />\n  <isLevelPack value=\"false\" />\n"
                + "  <dependencyPackHash />\n  <requiredVersion />\n  <subPackCount value=\"0\" />\n</SSetupData>\n";
        }

        private static string TextMetaXml()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<CExtraTextMetaFile>\n  <hasGlobalTextFile value=\"true\" />\n"
                + "  <hasAdditionalText value=\"false\" />\n  <isTitleUpdate value=\"false\" />\n</CExtraTextMetaFile>\n";
        }

        private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

        internal static string CheckName(string name, string parameter)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A name is required.", parameter);
            foreach (char c in name)
            {
                bool ok = c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_';
                if (!ok) throw new ArgumentException($"'{name}' can only contain letters, digits and underscores.", parameter);
            }
            return name;
        }
    }
}
