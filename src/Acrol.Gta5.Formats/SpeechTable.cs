using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Builds the speech data file that tells the game which clips a voice has for a given context
    /// (for a radio DJ: a song, the time of day, what comes next). See docs/native-findings.md.
    /// </summary>
    public sealed class SpeechTable
    {
        private sealed class Context
        {
            public Context(string voice, string name, string bank, byte[] lengths) { Voice = voice; Name = name; Bank = bank; Lengths = lengths; }
            public string Voice { get; }
            public string Name { get; }
            public string Bank { get; }
            public byte[] Lengths { get; }
        }

        private readonly List<Context> _contexts = new List<Context>();

        /// <summary>
        /// Adds the clips of one context. The game expects them in the bank as "context_01", "context_02" and so on.
        /// </summary>
        /// <param name="voice">Voice name, for example DJ_RADIO_01_INTRO.</param>
        /// <param name="context">Context name, for example the file name of a song.</param>
        /// <param name="bank">Path of the bank holding the clips: wave pack, backslash, file name.</param>
        /// <param name="clipMs">Length of each clip in milliseconds.</param>
        public void Add(string voice, string context, string bank, IReadOnlyList<int> clipMs)
        {
            if (clipMs == null || clipMs.Count == 0 || clipMs.Count > byte.MaxValue) throw new ArgumentException("A context needs 1 to 255 clips.", nameof(clipMs));
            _contexts.Add(new Context(voice, context, bank, clipMs.Select(ms => LengthCode(ms)).ToArray()));
        }

        /// <summary>
        /// Text whose hash is the key of a voice and context pair: both name hashes combined with exclusive or,
        /// written in upper-case hexadecimal without leading zeros.
        /// </summary>
        public static string KeyName(string voice, string context)
        {
            return (Joaat.Hash(voice) ^ Joaat.Hash(context)).ToString("X", CultureInfo.InvariantCulture);
        }

        /// <summary>Clip length as stored: tenths of a second, rounded, plus one.</summary>
        private static byte LengthCode(int ms)
        {
            int code = (ms + 50) / 100 + 1;
            if (code > byte.MaxValue) throw new ArgumentException("A DJ line can last 25 seconds at most.");
            return (byte)code;
        }

        public byte[] ToArray()
        {
            if (_contexts.Count == 0) throw new InvalidOperationException("The speech table is empty.");
            var rel = new RelWriter(RelWriter.SpeechVersion);
            List<string> banks = _contexts.Select(c => c.Bank).Distinct().ToList();
            List<string> voices = _contexts.Select(c => c.Voice).Distinct().ToList();
            foreach (string bank in banks) rel.AddPackName(bank);

            int nameOffset = 0;     // position each entry's name would have in a name list, kept in bank entries
            void Add(RelItem item)
            {
                rel.Add(item);
                nameOffset += item.Name.Length + 1;
            }

            string LengthsName(Context c) => $"{c.Voice}_{c.Name}_0";

            foreach (Context c in _contexts)
                Add(new RelItem(LengthsName(c), new[] { (byte)c.Lengths.Length }.Concat(c.Lengths).ToArray()));

            foreach (Context c in _contexts)
            {
                string key = KeyName(c.Voice, c.Name);
                int bank = banks.IndexOf(c.Bank);
                Add(new RelItem(key, new[] { (byte)c.Lengths.Length, (byte)bank, (byte)(bank >> 8) }));

                var lengths = new RelItem(key + "_VD", BitConverter.GetBytes(Joaat.Hash(LengthsName(c))));
                lengths.HashOffsets.Add(0);
                Add(lengths);
            }

            foreach (string voice in voices) Add(new RelItem(voice, new byte[] { 0 }));

            for (int i = 0; i < banks.Count; i++)
            {
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(4u | (uint)nameOffset << 8);    // entry type, then the name position
                    w.Write(Joaat.Hash(banks[i]));
                    var item = new RelItem(i.ToString(CultureInfo.InvariantCulture), ms.ToArray());
                    item.PackOffsets.Add(4);
                    Add(item);
                }
            }
            return rel.ToArray();
        }
    }
}
