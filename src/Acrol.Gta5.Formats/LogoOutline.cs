using System;
using System.Collections.Generic;
using System.Linq;

namespace Acrol.Gta5.Formats
{
    /// <summary>Turns a small picture into outlines around its light parts, for the vector shapes of the HUD.</summary>
    public static class LogoOutline
    {
        /// <summary>Width and height of a wheel icon in the movie's units. The outlines are centred on zero.</summary>
        public const int Units = 1280;

        /// <summary>The game's own HUD shapes have up to about 200 corners.</summary>
        private const int MaxCorners = 400;

        public readonly struct Point
        {
            public Point(int x, int y) { X = x; Y = y; }
            public int X { get; }
            public int Y { get; }
        }

        /// <param name="light">Lightness of each pixel, row by row, of a square picture. What lies outside the round icon is cut off.</param>
        /// <returns>Closed outlines, with the light side always on the right when walking along them. Empty for a dark picture.</returns>
        public static IReadOnlyList<Point[]> Trace(byte[] light, int size)
        {
            if (light == null) throw new ArgumentNullException(nameof(light));
            if (size < 1 || light.Length != size * size) throw new ArgumentException("The picture must be square.", nameof(light));
            List<(double X, double Y)[]> full = Contours(Round(light, size), size);
            for (double tolerance = 0.15; ; tolerance *= 1.3)
            {
                double scale = (double)Units / size;
                List<Point[]> result = full.Select(c => Simplify(c, tolerance)).Where(c => Math.Abs(Area(c)) >= 1.5)
                    .Select(c => c.Select(p => new Point(ToUnits(p.X), ToUnits(p.Y))).ToArray()).ToList();
                // Very busy pictures: give up the smallest details last.
                if (result.Sum(c => c.Length) <= MaxCorners || tolerance > 3) return Largest(result);

                int ToUnits(double v) => (int)Math.Max(-Units / 2, Math.Min(Units / 2, Math.Round(v * scale) - Units / 2));
            }
        }

        /// <summary>Darkens what is outside the circle. It ends a little early, so that no outline touches the icon's edge.</summary>
        private static byte[] Round(byte[] light, int size)
        {
            var result = new byte[light.Length];
            for (int i = 0; i < light.Length; i++)
            {
                double x = i % size + 0.5 - size / 2.0, y = i / size + 0.5 - size / 2.0;
                result[i] = (byte)(light[i] * Math.Max(0, Math.Min(1, size / 2.0 - Math.Sqrt(x * x + y * y))));
            }
            return result;
        }

        private static List<Point[]> Largest(List<Point[]> outlines)
        {
            int corners = 0;
            return outlines.OrderByDescending(o => Math.Abs(Area(o.Select(p => ((double)p.X, (double)p.Y)).ToArray()))).TakeWhile(o => (corners += o.Length) <= MaxCorners).ToList();
        }

        /// <summary>
        /// Walks around the light parts ("marching squares"). Corners of the squares are pixel centres; the line crosses
        /// between a light and a dark one where the lightness would be half, which keeps smooth edges smooth.
        /// </summary>
        private static List<(double X, double Y)[]> Contours(byte[] light, int size)
        {
            int width = size + 2;       // a dark margin closes every outline
            double At(int x, int y) => x < 1 || y < 1 || x > size || y > size ? 0 : light[(y - 1) * size + x - 1];
            const double half = 127.5;

            // A crossing is named after the pixel left of or above it: even numbers to its right, odd numbers below.
            var next = new Dictionary<int, int>();
            for (int y = 0; y < width - 1; y++)
            for (int x = 0; x < width - 1; x++)
            {
                double tl = At(x, y), tr = At(x + 1, y), br = At(x + 1, y + 1), bl = At(x, y + 1);
                int top = 2 * (y * width + x), left = top + 1, bottom = top + 2 * width, right = left + 2;
                bool joined = (tl + tr + br + bl) / 4 > half;
                switch ((tl > half ? 8 : 0) | (tr > half ? 4 : 0) | (br > half ? 2 : 0) | (bl > half ? 1 : 0))
                {
                    case 8: next[top] = left; break;
                    case 4: next[right] = top; break;
                    case 2: next[bottom] = right; break;
                    case 1: next[left] = bottom; break;
                    case 12: next[right] = left; break;
                    case 6: next[bottom] = top; break;
                    case 3: next[left] = right; break;
                    case 9: next[top] = bottom; break;
                    case 7: next[left] = top; break;
                    case 11: next[top] = right; break;
                    case 13: next[right] = bottom; break;
                    case 14: next[bottom] = left; break;
                    case 10 when joined: next[top] = right; next[bottom] = left; break;
                    case 10: next[top] = left; next[bottom] = right; break;
                    case 5 when joined: next[left] = top; next[right] = bottom; break;
                    case 5: next[right] = top; next[left] = bottom; break;
                }
            }

            var result = new List<(double, double)[]>();
            foreach (int start in next.Keys.OrderBy(k => k).ToList())
            {
                var line = new List<(double, double)>();
                for (int at = start; next.TryGetValue(at, out int to); at = to)
                {
                    next.Remove(at);
                    int x = at / 2 % width, y = at / 2 / width;
                    bool down = at % 2 == 1;
                    double a = At(x, y), b = down ? At(x, y + 1) : At(x + 1, y), part = (half - a) / (b - a);
                    line.Add((x - 0.5 + (down ? 0 : part), y - 0.5 + (down ? part : 0)));       // pixel 1 covers 0 to 1
                }
                if (line.Count > 2) result.Add(line.ToArray());
            }
            return result;
        }

        /// <summary>Drops corners that are closer than the tolerance to the line without them (Douglas-Peucker).</summary>
        private static (double X, double Y)[] Simplify((double X, double Y)[] line, double tolerance)
        {
            int far = 0;
            for (int i = 1; i < line.Length; i++) if (Square(line[i], line[0]) > Square(line[far], line[0])) far = i;
            var keep = new bool[line.Length + 1];
            keep[0] = keep[far] = true;
            var parts = new Stack<(int From, int To)>();
            parts.Push((0, far));
            parts.Push((far, line.Length));
            while (parts.Count > 0)
            {
                (int from, int to) = parts.Pop();
                (double X, double Y) a = line[from], b = line[to % line.Length];
                double length = Math.Sqrt(Square(a, b)), worst = tolerance;
                int at = -1;
                for (int i = from + 1; i < to; i++)
                {
                    double d = length < 1e-9 ? Math.Sqrt(Square(line[i], a)) : Math.Abs((b.X - a.X) * (a.Y - line[i].Y) - (a.X - line[i].X) * (b.Y - a.Y)) / length;
                    if (d > worst) (worst, at) = (d, i);
                }
                if (at < 0) continue;
                keep[at] = true;
                parts.Push((from, at));
                parts.Push((at, to));
            }
            return line.Where((_, i) => keep[i]).ToArray();
        }

        private static double Square((double X, double Y) a, (double X, double Y) b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

        private static double Area((double X, double Y)[] line)
        {
            double sum = 0;
            for (int i = 0; i < line.Length; i++)
            {
                (double X, double Y) a = line[i], b = line[(i + 1) % line.Length];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return sum / 2;
        }
    }
}
