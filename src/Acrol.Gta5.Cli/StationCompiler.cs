using Acrol.Backends;
using Acrol.Core.Model;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <param name="Notes">What the game cannot do as the pack asks.</param>
public sealed record CompiledStation(RadioStation Station, IReadOnlyList<string> Notes);

/// <summary>Translates a built pack into the game's terms. Audio is decoded later, one file at a time.</summary>
public static class StationCompiler
{
    /// <summary>Flags of a base-game station. With these, the game adds its own news.</summary>
    private const uint FlagsWithNews = 0xAA800A54;

    /// <summary>Flags of working add-on stations. No news was heard with these.</summary>
    private const uint FlagsWithoutNews = 0xAAA809AA;

    /// <summary>The base game's own adverts list. Its adverts play from the player's game; nothing of them is in our pack.</summary>
    private const uint GameAdvertsList = 0xBFEE598E;

    /// <summary>After all of the game's own stations.</summary>
    private const int FirstWheelOrder = 22500;

    public static CompiledStation Compile(StationPack pack, string packPath, int place)
    {
        // The station's entry and its slot must have the same name, as on every station of the game.
        string name = HudMovie.StationName(place);
        var station = new RadioStation(name, name, Text(pack.Name), FirstWheelOrder + 100 * place)
        {
            Flags = pack.GameContent.News ? FlagsWithNews : FlagsWithoutNews
        };
        var notes = new List<string>();

        Add("music", RadioTrackCategory.Music, "song", pack.Tracks);
        Add("idents", RadioTrackCategory.Idents, "ident", pack.Idents);

        // A clip about one song would announce the wrong one, since the game picks clips and songs independently.
        List<Segment> loose = pack.Segments.Where(s => s.Tracks.Count == 0).ToList();
        Add("djsolo", RadioTrackCategory.DjSolo, "dj", loose);
        Add("adverts", RadioTrackCategory.Adverts, "ad", pack.Ads);
        if (pack.GameContent.Ads) station.ExternalTrackLists.Add(GameAdvertsList);

        int tied = pack.Segments.Count - loose.Count;
        if (tied > 0) notes.Add($"{tied} DJ clip(s) about a particular song left out: the game cannot keep them with their song yet.");
        if (loose.Any(s => s.Overlay)) notes.Add("DJ clips play between songs, not over them.");
        if (pack.Tracks.Concat<AudioItem>(pack.Segments).Concat(pack.Idents).Concat(pack.Ads).Any(i => i.Weight != 1))
            notes.Add("\"weight\" ignored: the game picks by its own rules.");
        if (HasWishes(pack.Rotation)) notes.Add("\"rotation\" ignored: the game decides what plays when.");
        return new CompiledStation(station, notes);

        void Add(string list, RadioTrackCategory category, string kind, IReadOnlyList<AudioItem> items)
        {
            if (items.Count == 0) return;
            RadioTrackList target = station.AddList(list, category);
            for (int i = 0; i < items.Count; i++)
            {
                AudioItem item = items[i];
                string file = item.File;
                int frames = PackSound.CountFrames(packPath, file);
                if (!AwcStreamWriter.Fits(2, frames)) throw new BackendException($"{Path.GetFileName(packPath)}: \"{file}\" is too long. The game takes about 90 minutes per file.");
                var stream = new RadioStream($"s{place:00}_{kind}_{i + 1:000}", PackSound.SampleRate, frames, () => Sound(item, frames));
                if (item is Track t) stream.Cues.Add(new RadioCue(0, Math.Max(1, stream.DurationMs), Text(t.Title), Text(t.Artist)));
                target.Streams.Add(stream);
            }
        }

        (short[] Left, short[] Right) Sound(AudioItem item, int frames)
        {
            (short[] left, short[] right) = PackSound.Decode(packPath, item.File, frames);
            // The pack's own level already includes the author's gain.
            GameLevel.Apply(left, right, item.LoudnessLufs!.Value, item.GainDb);
            return (left, right);
        }
    }

    /// <summary>The game reads "~" as the start of a formatting code.</summary>
    private static string Text(string text) => text.Replace('~', '-');

    private static bool HasWishes(Rotation r) =>
        (r.NoRepeatWindow ?? r.ArtistSeparation ?? r.CrossfadeMs ?? r.BreakEveryTracksMin ?? r.BreakEveryTracksMax ?? r.BreakMaxAds) != null
        || (r.IntroProbability ?? r.OutroProbability ?? r.ChatterProbability ?? r.SweeperProbability) != null;
}
