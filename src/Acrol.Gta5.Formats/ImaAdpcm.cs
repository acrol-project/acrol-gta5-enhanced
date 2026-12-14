using System;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// IMA ADPCM, 4 bits per sample, as used in multi-channel AWC streams:
    /// each 2048-byte chunk is a 4-byte state header (step index, predictor) and 4088 samples, low nibble first.
    /// </summary>
    public static class ImaAdpcm
    {
        public const int ChunkBytes = 2048;
        public const int SamplesPerChunk = (ChunkBytes - 4) * 2;

        private static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };

        private static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166,
            1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845,
            8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };

        /// <summary>Encoder state carried from one chunk to the next.</summary>
        public struct State
        {
            public int Predictor;
            public int StepIndex;
        }

        /// <summary>
        /// Encodes up to <see cref="SamplesPerChunk"/> samples into one chunk. Missing samples are encoded as silence.
        /// </summary>
        public static void EncodeChunk(short[] samples, long offset, ref State state, byte[] destination, int destinationOffset)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (destination == null) throw new ArgumentNullException(nameof(destination));

            destination[destinationOffset] = (byte)state.StepIndex;
            destination[destinationOffset + 1] = 0;
            destination[destinationOffset + 2] = (byte)state.Predictor;
            destination[destinationOffset + 3] = (byte)(state.Predictor >> 8);

            for (int i = 0; i < SamplesPerChunk; i += 2)
            {
                int low = EncodeSample(Sample(samples, offset + i), ref state);
                int high = EncodeSample(Sample(samples, offset + i + 1), ref state);
                destination[destinationOffset + 4 + i / 2] = (byte)(low | (high << 4));
            }
        }

        /// <summary>Decodes one chunk. Used to check the encoder.</summary>
        public static void DecodeChunk(byte[] source, int sourceOffset, short[] destination, int destinationOffset)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (destination == null) throw new ArgumentNullException(nameof(destination));

            var state = new State
            {
                StepIndex = source[sourceOffset],
                Predictor = (short)(source[sourceOffset + 2] | (source[sourceOffset + 3] << 8))
            };
            for (int i = 0; i < SamplesPerChunk; i++)
            {
                int b = source[sourceOffset + 4 + i / 2];
                int nibble = (i & 1) == 0 ? b & 0xF : b >> 4;
                destination[destinationOffset + i] = (short)DecodeNibble(nibble, ref state);
            }
        }

        private static short Sample(short[] samples, long index) => index < samples.LongLength ? samples[index] : (short)0;

        private static int EncodeSample(int sample, ref State state)
        {
            int step = StepTable[state.StepIndex];
            int diff = sample - state.Predictor;
            int nibble = 0;
            if (diff < 0) { nibble = 8; diff = -diff; }
            if (diff >= step) { nibble |= 4; diff -= step; }
            if (diff >= step >> 1) { nibble |= 2; diff -= step >> 1; }
            if (diff >= step >> 2) { nibble |= 1; }
            DecodeNibble(nibble, ref state);
            return nibble;
        }

        private static int DecodeNibble(int nibble, ref State state)
        {
            int step = StepTable[state.StepIndex];
            int delta = step >> 3;
            if ((nibble & 4) != 0) delta += step;
            if ((nibble & 2) != 0) delta += step >> 1;
            if ((nibble & 1) != 0) delta += step >> 2;
            if ((nibble & 8) != 0) delta = -delta;

            int predictor = state.Predictor + delta;
            if (predictor > short.MaxValue) predictor = short.MaxValue;
            else if (predictor < short.MinValue) predictor = short.MinValue;

            int index = state.StepIndex + IndexTable[nibble];
            if (index < 0) index = 0;
            else if (index > 88) index = 88;

            state.Predictor = predictor;
            state.StepIndex = index;
            return predictor;
        }
    }
}
