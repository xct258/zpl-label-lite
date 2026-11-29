using System;
using System.Collections.Generic;
using System.Text;

namespace ZplLabelLite
{
    internal sealed class Code128Result
    {
        public int[] Runs;      // 每个连续条/空的模块数，从黑条开始
        public int Modules;     // 总模块数
        public string Error;

        public Code128Result()
        {
            Runs = new int[0];
            Modules = 0;
        }
    }

    /// <summary>
    /// 极简 Code 128-B 编码器：只需支持英文、数字与常用符号。
    /// 图案表来自 Code 128 标准（107 个符号，最后一个是 13 模块的停止符）。
    /// </summary>
    internal static class Code128
    {
        private const int StartB = 104;
        private const int Stop = 106;

        private static readonly int[] Patterns = new int[]
        {
            0x06CC, 0x066C, 0x0666, 0x0498, 0x048C, 0x044C, 0x04C8, 0x04C4,
            0x0464, 0x0648, 0x0644, 0x0624, 0x059C, 0x04DC, 0x04CE, 0x05CC,
            0x04EC, 0x04E6, 0x0672, 0x065C, 0x064E, 0x06E4, 0x0674, 0x076E,
            0x074C, 0x072C, 0x0726, 0x0764, 0x0734, 0x0732, 0x06D8, 0x06C6,
            0x0636, 0x0518, 0x0458, 0x0446, 0x0588, 0x0468, 0x0462, 0x0688,
            0x0628, 0x0622, 0x05B8, 0x058E, 0x046E, 0x05D8, 0x05C6, 0x0476,
            0x0776, 0x068E, 0x062E, 0x06E8, 0x06E2, 0x06EE, 0x0758, 0x0746,
            0x0716, 0x0768, 0x0762, 0x071A, 0x077A, 0x0642, 0x078A, 0x0530,
            0x050C, 0x04B0, 0x0486, 0x042C, 0x0426, 0x0590, 0x0584, 0x04D0,
            0x04C2, 0x0434, 0x0432, 0x0612, 0x0650, 0x07BA, 0x0614, 0x047A,
            0x053C, 0x04BC, 0x049E, 0x05E4, 0x04F4, 0x04F2, 0x07A4, 0x0794,
            0x0792, 0x06DE, 0x06F6, 0x07B6, 0x0578, 0x051E, 0x045E, 0x05E8,
            0x05E2, 0x07A8, 0x07A2, 0x05DE, 0x05EE, 0x075E, 0x07AE, 0x0684,
            0x0690, 0x069C, 0x18EB
        };

        public static Code128Result Encode(string data)
        {
            Code128Result result = new Code128Result();
            if (string.IsNullOrEmpty(data))
            {
                return result;
            }

            List<int> codes = new List<int>();
            codes.Add(StartB);

            for (int i = 0; i < data.Length; i++)
            {
                char ch = data[i];
                if (ch < 32 || ch > 126)
                {
                    result.Error = "条码仅支持英文、数字和常用符号";
                    return result;
                }
                codes.Add(ch - 32);
            }

            int checksum = StartB;
            for (int i = 1; i < codes.Count; i++)
            {
                checksum += codes[i] * i;
            }
            codes.Add(checksum % 103);
            codes.Add(Stop);

            StringBuilder bits = new StringBuilder();
            for (int i = 0; i < codes.Count; i++)
            {
                int code = codes[i];
                int pattern = Patterns[code];
                int length = code == Stop ? 13 : 11;
                for (int bit = length - 1; bit >= 0; bit--)
                {
                    bits.Append(((pattern >> bit) & 1) == 1 ? '1' : '0');
                }
            }

            List<int> runs = new List<int>();
            int current = 1;
            int count = 0;
            for (int i = 0; i < bits.Length; i++)
            {
                int value = bits[i] == '1' ? 1 : 0;
                if (i == 0)
                {
                    current = value;
                    count = 1;
                    continue;
                }
                if (value == current)
                {
                    count++;
                }
                else
                {
                    runs.Add(count);
                    current = value;
                    count = 1;
                }
            }
            runs.Add(count);

            result.Runs = runs.ToArray();
            result.Modules = bits.Length;
            return result;
        }
    }
}
