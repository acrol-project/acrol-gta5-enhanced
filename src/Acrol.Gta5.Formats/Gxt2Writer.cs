using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>Writes a GXT2 text table: text keyed by the Joaat hash of its label.</summary>
    public sealed class Gxt2Writer
    {
        private const uint Magic = 0x47585432; // bytes "2TXG"

        private readonly Dictionary<uint, string> _entries = new Dictionary<uint, string>();

        public void Add(string label, string text) => Add(Joaat.Hash(label), text);

        public void Add(uint key, string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (text.IndexOf('\0') >= 0) throw new ArgumentException("Text cannot contain a null character.", nameof(text));
            _entries[key] = text;
        }

        public byte[] ToArray()
        {
            var sorted = _entries.OrderBy(e => e.Key).ToList();
            int textStart = 8 + 8 * sorted.Count + 8;

            using (var texts = new MemoryStream())
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Magic);
                w.Write(sorted.Count);
                foreach (var e in sorted)
                {
                    w.Write(e.Key);
                    w.Write((uint)(textStart + texts.Position));
                    byte[] bytes = Encoding.UTF8.GetBytes(e.Value);
                    texts.Write(bytes, 0, bytes.Length);
                    texts.WriteByte(0);
                }
                w.Write(Magic);
                w.Write((uint)(textStart + texts.Length)); // total file length
                w.Write(texts.ToArray());
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
