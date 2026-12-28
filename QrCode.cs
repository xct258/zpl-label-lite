using System;
using System.Collections.Generic;
using System.Text;

namespace ZplLabelLite
{
    internal sealed class QrCodeResult
    {
        public bool[,] Modules;
        public int Size;
        public int Version;
        public int Mask;
        public string Error;
    }

    /// <summary>
    /// 轻量二维码编码器：字节模式、纠错等级 M、版本 1–10（最多约 213 字节）。
    /// 仅依赖 BCL，输出模块矩阵供标签渲染使用。
    /// </summary>
    internal static class QrCode
    {
        private const int MaxVersion = 10;

        private static readonly int[] EccPerBlock = new int[]
        {
            10, 16, 26, 18, 24, 16, 18, 22, 22, 26
        };

        private static readonly int[][] DataBlocks = new int[][]
        {
            new int[] { 16 },
            new int[] { 28 },
            new int[] { 44 },
            new int[] { 32, 32 },
            new int[] { 43, 43 },
            new int[] { 27, 27, 27, 27 },
            new int[] { 31, 31, 31, 31 },
            new int[] { 38, 38, 39, 39 },
            new int[] { 36, 36, 36, 37, 37 },
            new int[] { 43, 43, 43, 43, 44 }
        };

        private static readonly int[] Exp = new int[512];
        private static readonly int[] Log = new int[256];

        static QrCode()
        {
            int value = 1;
            for (int i = 0; i < 255; i++)
            {
                Exp[i] = value;
                Log[value] = i;
                value <<= 1;
                if ((value & 0x100) != 0)
                {
                    value ^= 0x11D;
                }
            }
            for (int i = 255; i < 512; i++)
            {
                Exp[i] = Exp[i - 255];
            }
        }

        public static QrCodeResult Encode(string text)
        {
            QrCodeResult result = new QrCodeResult();

            byte[] data = Encoding.UTF8.GetBytes(text ?? "");
            int version = 0;
            int dataCodewords = 0;
            for (int v = 1; v <= MaxVersion; v++)
            {
                int countBits = v <= 9 ? 8 : 16;
                int capacity = Sum(DataBlocks[v - 1]);
                long need = 4L + countBits + 8L * data.Length;
                if (need <= capacity * 8L)
                {
                    version = v;
                    dataCodewords = capacity;
                    break;
                }
            }

            if (version == 0)
            {
                result.Error = "二维码内容过长，请缩短";
                return result;
            }

            List<bool> bits = new List<bool>();
            AddBits(bits, 4, 4);
            AddBits(bits, data.Length, version <= 9 ? 8 : 16);
            for (int i = 0; i < data.Length; i++)
            {
                AddBits(bits, data[i], 8);
            }

            int capacityBits = dataCodewords * 8;
            int terminator = Math.Min(4, capacityBits - bits.Count);
            for (int i = 0; i < terminator; i++)
            {
                bits.Add(false);
            }
            while ((bits.Count % 8) != 0)
            {
                bits.Add(false);
            }

            List<byte> dataBytes = new List<byte>();
            for (int i = 0; i < bits.Count; i += 8)
            {
                int value = 0;
                for (int j = 0; j < 8; j++)
                {
                    value = (value << 1) | (bits[i + j] ? 1 : 0);
                }
                dataBytes.Add((byte)value);
            }

            byte pad = 0xEC;
            while (dataBytes.Count < dataCodewords)
            {
                dataBytes.Add(pad);
                pad = pad == 0xEC ? (byte)0x11 : (byte)0xEC;
            }

            int[] blockSizes = DataBlocks[version - 1];
            int eccCount = EccPerBlock[version - 1];
            List<byte[]> dataBlocks = new List<byte[]>();
            List<byte[]> eccBlocks = new List<byte[]>();
            int offset = 0;
            for (int i = 0; i < blockSizes.Length; i++)
            {
                byte[] block = new byte[blockSizes[i]];
                Array.Copy(dataBytes.ToArray(), offset, block, 0, block.Length);
                offset += block.Length;
                dataBlocks.Add(block);
                eccBlocks.Add(ReedSolomon(block, eccCount));
            }

            List<byte> codewords = new List<byte>();
            int maxData = 0;
            for (int i = 0; i < blockSizes.Length; i++)
            {
                if (blockSizes[i] > maxData)
                {
                    maxData = blockSizes[i];
                }
            }
            for (int i = 0; i < maxData; i++)
            {
                for (int b = 0; b < dataBlocks.Count; b++)
                {
                    if (i < dataBlocks[b].Length)
                    {
                        codewords.Add(dataBlocks[b][i]);
                    }
                }
            }
            for (int i = 0; i < eccCount; i++)
            {
                for (int b = 0; b < eccBlocks.Count; b++)
                {
                    codewords.Add(eccBlocks[b][i]);
                }
            }

            int size = version * 4 + 17;
            bool[,] reserved;
            bool[,] baseMatrix = BuildBase(version, size, out reserved);
            PlaceData(baseMatrix, reserved, size, codewords.ToArray());

            bool[,] best = null;
            int bestMask = 0;
            int bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                bool[,] candidate = (bool[,])baseMatrix.Clone();
                ApplyMask(candidate, reserved, size, mask);
                PlaceFormat(candidate, size, mask);
                if (version >= 7)
                {
                    PlaceVersion(candidate, size, version);
                }
                int penalty = Penalty(candidate, size);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    best = candidate;
                    bestMask = mask;
                }
            }

            result.Modules = best;
            result.Size = size;
            result.Version = version;
            result.Mask = bestMask;
            return result;
        }

        private static int Sum(int[] values)
        {
            int total = 0;
            for (int i = 0; i < values.Length; i++)
            {
                total += values[i];
            }
            return total;
        }

        private static void AddBits(List<bool> bits, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                bits.Add(((value >> i) & 1) != 0);
            }
        }

        private static int GfMul(int a, int b)
        {
            if (a == 0 || b == 0)
            {
                return 0;
            }
            return Exp[Log[a] + Log[b]];
        }

        private static int[] Generator(int degree)
        {
            int[] polynomial = new int[degree + 1];
            polynomial[0] = 1;
            int length = 1;
            for (int i = 0; i < degree; i++)
            {
                int[] next = new int[degree + 1];
                for (int j = 0; j < length; j++)
                {
                    next[j] ^= polynomial[j];
                    next[j + 1] ^= GfMul(polynomial[j], Exp[i]);
                }
                polynomial = next;
                length++;
            }
            return polynomial;
        }

        private static byte[] ReedSolomon(byte[] data, int degree)
        {
            int[] generator = Generator(degree);
            int[] remainder = new int[degree];
            for (int i = 0; i < data.Length; i++)
            {
                int factor = data[i] ^ remainder[0];
                for (int j = 0; j < degree - 1; j++)
                {
                    remainder[j] = remainder[j + 1];
                }
                remainder[degree - 1] = 0;
                for (int j = 0; j < degree; j++)
                {
                    remainder[j] ^= GfMul(generator[j + 1], factor);
                }
            }

            byte[] result = new byte[degree];
            for (int i = 0; i < degree; i++)
            {
                result[i] = (byte)remainder[i];
            }
            return result;
        }

        private static bool[,] BuildBase(int version, int size, out bool[,] reserved)
        {
            bool[,] modules = new bool[size, size];
            reserved = new bool[size, size];

            PlaceFinder(modules, reserved, 0, 0);
            PlaceFinder(modules, reserved, 0, size - 7);
            PlaceFinder(modules, reserved, size - 7, 0);

            for (int i = 8; i < size - 8; i++)
            {
                modules[6, i] = (i % 2) == 0;
                reserved[6, i] = true;
                modules[i, 6] = (i % 2) == 0;
                reserved[i, 6] = true;
            }

            int[] align = AlignmentPositions(version, size);
            for (int a = 0; a < align.Length; a++)
            {
                for (int b = 0; b < align.Length; b++)
                {
                    int row = align[a];
                    int col = align[b];
                    if ((row == 6 && col == 6) ||
                        (row == 6 && col == size - 7) ||
                        (row == size - 7 && col == 6))
                    {
                        continue;
                    }
                    PlaceAlignment(modules, reserved, row, col);
                }
            }

            modules[size - 8, 8] = true;
            reserved[size - 8, 8] = true;

            for (int i = 0; i <= 8; i++)
            {
                reserved[8, i] = true;
                reserved[i, 8] = true;
            }
            for (int i = 0; i < 8; i++)
            {
                reserved[8, size - 1 - i] = true;
                reserved[size - 1 - i, 8] = true;
            }

            if (version >= 7)
            {
                for (int i = 0; i < 6; i++)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        reserved[i, size - 11 + j] = true;
                        reserved[size - 11 + j, i] = true;
                    }
                }
            }

            return modules;
        }

        private static void PlaceFinder(bool[,] modules, bool[,] reserved, int row, int col)
        {
            int size = modules.GetLength(0);
            for (int r = -1; r <= 7; r++)
            {
                for (int c = -1; c <= 7; c++)
                {
                    int rr = row + r;
                    int cc = col + c;
                    if (rr < 0 || rr >= size || cc < 0 || cc >= size)
                    {
                        continue;
                    }
                    bool black =
                        (r >= 0 && r <= 6 && (c == 0 || c == 6)) ||
                        (c >= 0 && c <= 6 && (r == 0 || r == 6)) ||
                        (r >= 2 && r <= 4 && c >= 2 && c <= 4);
                    modules[rr, cc] = black;
                    reserved[rr, cc] = true;
                }
            }
        }

        private static void PlaceAlignment(bool[,] modules, bool[,] reserved, int row, int col)
        {
            for (int r = -2; r <= 2; r++)
            {
                for (int c = -2; c <= 2; c++)
                {
                    bool black = (r == -2 || r == 2 || c == -2 || c == 2 || (r == 0 && c == 0));
                    modules[row + r, col + c] = black;
                    reserved[row + r, col + c] = true;
                }
            }
        }

        private static int[] AlignmentPositions(int version, int size)
        {
            if (version == 1)
            {
                return new int[0];
            }
            int count = version / 7 + 2;
            int step = (version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
            int[] result = new int[count];
            result[0] = 6;
            for (int i = count - 1, pos = size - 7; i >= 1; i--, pos -= step)
            {
                result[i] = pos;
            }
            return result;
        }

        private static void PlaceData(bool[,] modules, bool[,] reserved, int size, byte[] codewords)
        {
            int totalBits = codewords.Length * 8;
            int bitIndex = 0;
            bool upward = true;

            for (int col = size - 1; col > 0; col -= 2)
            {
                if (col == 6)
                {
                    col--;
                }
                for (int i = 0; i < size; i++)
                {
                    int row = upward ? size - 1 - i : i;
                    for (int c = 0; c < 2; c++)
                    {
                        int cc = col - c;
                        if (reserved[row, cc])
                        {
                            continue;
                        }
                        bool value = false;
                        if (bitIndex < totalBits)
                        {
                            value = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        }
                        modules[row, cc] = value;
                        bitIndex++;
                    }
                }
                upward = !upward;
            }
        }

        private static void ApplyMask(bool[,] modules, bool[,] reserved, int size, int mask)
        {
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (reserved[r, c])
                    {
                        continue;
                    }
                    if (MaskBit(mask, r, c))
                    {
                        modules[r, c] = !modules[r, c];
                    }
                }
            }
        }

        private static bool MaskBit(int mask, int row, int col)
        {
            switch (mask)
            {
                case 0: return ((row + col) & 1) == 0;
                case 1: return (row & 1) == 0;
                case 2: return (col % 3) == 0;
                case 3: return ((row + col) % 3) == 0;
                case 4: return (((row / 2) + (col / 3)) & 1) == 0;
                case 5: return ((row * col) % 2) + ((row * col) % 3) == 0;
                case 6: return ((((row * col) % 2) + ((row * col) % 3)) & 1) == 0;
                case 7: return ((((row + col) % 2) + ((row * col) % 3)) & 1) == 0;
                default: return false;
            }
        }

        private static int BitLength(int value)
        {
            int length = 0;
            while (value != 0)
            {
                length++;
                value >>= 1;
            }
            return length;
        }

        private static int BchRemainder(int data, int polynomial, int bits)
        {
            int value = data;
            int polyLength = BitLength(polynomial);
            while (BitLength(value) >= polyLength)
            {
                value ^= polynomial << (BitLength(value) - polyLength);
            }
            return value & ((1 << bits) - 1);
        }

        private static int FormatBits(int data)
        {
            int value = data << 10;
            return (value | BchRemainder(value, 0x537, 10)) ^ 0x5412;
        }

        private static void PlaceFormat(bool[,] modules, int size, int mask)
        {
            int format = FormatBits(mask); // 纠错等级 M = 00
            for (int i = 0; i < 15; i++)
            {
                bool bit = ((format >> i) & 1) != 0;
                if (i < 6)
                {
                    modules[i, 8] = bit;
                }
                else if (i < 8)
                {
                    modules[i + 1, 8] = bit;
                }
                else
                {
                    modules[size - 15 + i, 8] = bit;
                }

                if (i < 8)
                {
                    modules[8, size - 1 - i] = bit;
                }
                else if (i < 9)
                {
                    modules[8, 7] = bit;
                }
                else
                {
                    modules[8, 15 - i - 1] = bit;
                }
            }
            modules[size - 8, 8] = true;
        }

        private static void PlaceVersion(bool[,] modules, int size, int version)
        {
            int bits = (version << 12) | BchRemainder(version << 12, 0x1F25, 12);
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                modules[i / 3, size - 11 + (i % 3)] = bit;
                modules[size - 11 + (i % 3), i / 3] = bit;
            }
        }

        private static int Penalty(bool[,] modules, int size)
        {
            int penalty = 0;

            for (int r = 0; r < size; r++)
            {
                int runLength = 1;
                for (int c = 1; c < size; c++)
                {
                    if (modules[r, c] == modules[r, c - 1])
                    {
                        runLength++;
                    }
                    else
                    {
                        if (runLength >= 5)
                        {
                            penalty += 3 + (runLength - 5);
                        }
                        runLength = 1;
                    }
                }
                if (runLength >= 5)
                {
                    penalty += 3 + (runLength - 5);
                }
            }

            for (int c = 0; c < size; c++)
            {
                int runLength = 1;
                for (int r = 1; r < size; r++)
                {
                    if (modules[r, c] == modules[r - 1, c])
                    {
                        runLength++;
                    }
                    else
                    {
                        if (runLength >= 5)
                        {
                            penalty += 3 + (runLength - 5);
                        }
                        runLength = 1;
                    }
                }
                if (runLength >= 5)
                {
                    penalty += 3 + (runLength - 5);
                }
            }

            for (int r = 0; r < size - 1; r++)
            {
                for (int c = 0; c < size - 1; c++)
                {
                    bool value = modules[r, c];
                    if (value == modules[r, c + 1] &&
                        value == modules[r + 1, c] &&
                        value == modules[r + 1, c + 1])
                    {
                        penalty += 3;
                    }
                }
            }

            for (int r = 0; r < size; r++)
            {
                int window = 0;
                for (int c = 0; c < size; c++)
                {
                    window = ((window << 1) | (modules[r, c] ? 1 : 0)) & 0x7FF;
                    if (c >= 10 && (window == 0x5D0 || window == 0x05D))
                    {
                        penalty += 40;
                    }
                }
            }

            for (int c = 0; c < size; c++)
            {
                int window = 0;
                for (int r = 0; r < size; r++)
                {
                    window = ((window << 1) | (modules[r, c] ? 1 : 0)) & 0x7FF;
                    if (r >= 10 && (window == 0x5D0 || window == 0x05D))
                    {
                        penalty += 40;
                    }
                }
            }

            int dark = 0;
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (modules[r, c])
                    {
                        dark++;
                    }
                }
            }
            int percent = dark * 100 / (size * size);
            penalty += Math.Abs(percent - 50) / 5 * 10;

            return penalty;
        }
    }
}
