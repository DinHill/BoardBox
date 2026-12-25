using System;
using System.Collections.Generic;
using System.Text;

namespace BaseGame.Core
{
    /// <summary>
    /// Turns a short text, such as a room link, into a QR code (ISO/IEC 18004: bytes, error correction level M,
    /// versions 1 to 6). Made on the device, so no other website ever sees the link.
    /// </summary>
    public sealed class QrCode
    {
        /// <summary>The longest text that fits, in bytes.</summary>
        public const int MaxLength = 106;

        /// <summary>The empty edge that scanners need around the code, in squares.</summary>
        public const int Quiet = 4;

        // For versions 1 to 6 at level M: the bytes for data, the bytes for correction in each block, and the blocks.
        private static readonly int[] DataBytes = { 16, 28, 44, 64, 86, 108 };
        private static readonly int[] CheckBytes = { 10, 16, 26, 18, 24, 16 };
        private static readonly int[] Blocks = { 1, 1, 1, 2, 2, 4 };

        private const int Masks = 8;
        private const int FinderSize = 7;
        private readonly bool[,] dark;
        private readonly bool[,] isFixed;

        private QrCode(int version)
        {
            Size = 17 + version * 4;
            dark = new bool[Size, Size];
            isFixed = new bool[Size, Size];
        }

        /// <summary>The number of squares on each side, without the empty edge.</summary>
        public int Size { get; }

        /// <summary>True for a dark square. The first number goes right, the second down.</summary>
        public bool this[int x, int y] => dark[x, y];

        /// <summary>Makes the code. Throws when the text is empty or too long.</summary>
        public static QrCode Make(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? throw new ArgumentNullException(nameof(text)));
            if (bytes.Length == 0 || bytes.Length > MaxLength) throw new ArgumentException("A QR code here holds 1 to " + MaxLength + " bytes.", nameof(text));
            int version = 1;
            // Four bits say that these are bytes, and eight how many.
            while (DataBytes[version - 1] < bytes.Length + 2) version++;
            byte[] stream = Protect(Pack(bytes, DataBytes[version - 1]), CheckBytes[version - 1], Blocks[version - 1]);

            QrCode best = null;
            int lowest = int.MaxValue;
            for (int mask = 0; mask < Masks; mask++)
            {
                var code = new QrCode(version);
                code.DrawPatterns(version);
                code.DrawFormat(mask);
                code.DrawStream(stream, mask);
                int penalty = code.Penalty();
                if (penalty >= lowest) continue;
                lowest = penalty;
                best = code;
            }
            return best;
        }

        private static byte[] Pack(byte[] bytes, int room)
        {
            var packed = new byte[room];
            int bit = 0;
            void Add(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--, bit++)
                {
                    if ((value >> i & 1) != 0) packed[bit / 8] |= (byte)(0x80 >> bit % 8);
                }
            }
            Add(0b0100, 4);
            Add(bytes.Length, 8);
            foreach (byte value in bytes) Add(value, 8);
            // The end mark is four zeros, which fill the last byte.
            for (int at = bytes.Length + 2, filler = 0; at < room; at++, filler++) packed[at] = (byte)(filler % 2 == 0 ? 0xEC : 0x11);
            return packed;
        }

        // Splits the data into blocks, adds the correction bytes and mixes the blocks.
        private static byte[] Protect(byte[] data, int checks, int blocks)
        {
            int length = data.Length / blocks;
            var result = new List<byte>(data.Length + checks * blocks);
            var parts = new byte[blocks][];
            var checkParts = new byte[blocks][];
            byte[] divisor = DivisorOf(checks);
            for (int block = 0; block < blocks; block++)
            {
                parts[block] = new byte[length];
                Array.Copy(data, block * length, parts[block], 0, length);
                checkParts[block] = Remainder(parts[block], divisor);
            }
            for (int i = 0; i < length; i++) foreach (byte[] part in parts) result.Add(part[i]);
            for (int i = 0; i < checks; i++) foreach (byte[] part in checkParts) result.Add(part[i]);
            return result.ToArray();
        }

        // Reed-Solomon over the field of 256 numbers that QR codes use.
        private static byte[] DivisorOf(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 2);
            }
            return result;
        }

        private static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte value in data)
            {
                byte factor = (byte)(value ^ result[0]);
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }

        private static byte Multiply(byte a, byte b)
        {
            int result = 0;
            for (int i = 7; i >= 0; i--)
            {
                result = result << 1 ^ (result >> 7) * 0x11D;
                result ^= (b >> i & 1) * a;
            }
            return (byte)result;
        }

        private void Fix(int x, int y, bool isDark)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            dark[x, y] = isDark;
            isFixed[x, y] = true;
        }

        private void DrawPatterns(int version)
        {
            for (int i = 0; i < Size; i++)
            {
                Fix(6, i, i % 2 == 0);
                Fix(i, 6, i % 2 == 0);
            }
            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);
            if (version == 1) return;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++) Fix(Size - FinderSize + dx, Size - FinderSize + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
        }

        private void DrawFinder(int x, int y)
        {
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    int ring = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Fix(x + dx, y + dy, ring != 2 && ring != 4);
                }
            }
        }

        // Which mask and correction level the code has, twice.
        private void DrawFormat(int mask)
        {
            // Level M is 00, so only the mask is left.
            int rest = mask;
            for (int i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
            int bits = (mask << 10 | rest) ^ 0x5412;
            bool Bit(int i) => (bits >> i & 1) != 0;

            for (int i = 0; i <= 5; i++) Fix(8, i, Bit(i));
            Fix(8, 7, Bit(6));
            Fix(8, 8, Bit(7));
            Fix(7, 8, Bit(8));
            for (int i = 9; i < 15; i++) Fix(14 - i, 8, Bit(i));

            for (int i = 0; i < 8; i++) Fix(Size - 1 - i, 8, Bit(i));
            for (int i = 8; i < 15; i++) Fix(8, Size - 15 + i, Bit(i));
            Fix(8, Size - 8, true);
        }

        // Two columns at a time from the right, up and then down again.
        private void DrawStream(byte[] stream, int mask)
        {
            int bit = 0;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                bool isUp = (right + 1 & 2) == 0;
                for (int step = 0; step < Size; step++)
                {
                    int y = isUp ? Size - 1 - step : step;
                    for (int x = right; x > right - 2; x--)
                    {
                        if (isFixed[x, y]) continue;
                        // A few squares at the end can be left over.
                        bool isDark = bit < stream.Length * 8 && (stream[bit / 8] >> 7 - bit % 8 & 1) != 0;
                        dark[x, y] = isDark != IsMasked(mask, x, y);
                        bit++;
                    }
                }
            }
        }

        private static bool IsMasked(int mask, int x, int y) => mask switch
        {
            0 => (x + y) % 2 == 0,
            1 => y % 2 == 0,
            2 => x % 3 == 0,
            3 => (x + y) % 3 == 0,
            4 => (x / 3 + y / 2) % 2 == 0,
            5 => x * y % 2 + x * y % 3 == 0,
            6 => (x * y % 2 + x * y % 3) % 2 == 0,
            _ => ((x + y) % 2 + x * y % 3) % 2 == 0
        };

        // How hard the code is to read: long runs, blocks, shapes like a finder, and too much of one colour.
        private int Penalty()
        {
            int penalty = 0;
            int darkCount = 0;
            for (int a = 0; a < Size; a++)
            {
                penalty += LinePenalty(a, true) + LinePenalty(a, false);
                for (int b = 0; b < Size; b++)
                {
                    if (dark[a, b]) darkCount++;
                    if (a + 1 < Size && b + 1 < Size && dark[a, b] == dark[a + 1, b] && dark[a, b] == dark[a, b + 1] && dark[a, b] == dark[a + 1, b + 1]) penalty += 3;
                }
            }
            return penalty + Math.Abs(darkCount * 20 - Size * Size * 10) / (Size * Size) * 10;
        }

        private int LinePenalty(int line, bool isRow)
        {
            bool At(int i) => isRow ? dark[i, line] : dark[line, i];
            int penalty = 0;
            int run = 1;
            int last = 0;
            for (int i = 0; i < Size; i++)
            {
                if (i > 0) run = At(i) == At(i - 1) ? run + 1 : 1;
                if (run == 5) penalty += 3;
                else if (run > 5) penalty++;
                last = (last << 1 | (At(i) ? 1 : 0)) & 0x7FF;
                if (i >= 10 && (last == 0b10111010000 || last == 0b00001011101)) penalty += 40;
            }
            return penalty;
        }
    }
}
