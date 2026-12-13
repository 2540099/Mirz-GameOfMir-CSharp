using System;

namespace RunGate.Common
{
    /// <summary>
    /// EDCode.pas 的 1:1 移植（6bit 编码 / 解码）。
    ///
    /// 编码规则【事实】：把字节流每 6 位一段，加上 $3C 偏移输出为字符；
    /// 因此输出字符范围是 $3C..$7B，天然不会出现 '#'($23)、'!'($21)、'*'($2A)。
    /// </summary>
    public static class EDCode
    {
        private const byte MAGIC_BYTE = 0x3C;

        // Decode6BitBuf 中的 Masks: array[2..6] of byte = ($FC, $F8, $F0, $E0, $C0)
        // 注意是 array[2..6]，所以下标 2..6 依次为 FC F8 F0 E0 C0（下标 0/1 不存在）。
        // 实际只用到 bitpos = 2/4/6 -> FC / F0 / C0。
        private static readonly byte[] Masks =
        {
            0x00, 0x00,   // [0], [1] 占位
            0xFC, 0xF8, 0xF0, 0xE0, 0xC0,   // [2..6]
        };

        // EDCode.pas 用全局 EncBuf / TempBuf + 临界区串行化。
        // 本程序全部在 UI 线程运行，但保留同样的临界区结构（【事实】原实现如此）。
        private static readonly object CSEncode = new object();
        private static readonly byte[] EncBuf = new byte[10240 + 100];
        private static readonly byte[] TempBuf = new byte[10240];

        // ------------------------------------------------------------------
        // procedure Encode6BitBuf (src, dest: PChar; srclen, destlen: integer);
        // ------------------------------------------------------------------
        private static void Encode6BitBuf(byte[] src, int srcOff, int srclen, byte[] dest, int destlen)
        {
            int i, restcount, destpos;
            byte made, ch, rest;

            try
            {
                restcount = 0;
                rest = 0;
                destpos = 0;
                for (i = 0; i < srclen; i++)
                {
                    if (destpos >= destlen) break;
                    ch = src[srcOff + i];
                    made = (byte)((rest | (ch >> (2 + restcount))) & 0x3F);
                    rest = (byte)(((ch << (8 - (2 + restcount))) >> 2) & 0x3F);
                    restcount += 2;

                    if (restcount < 6)
                    {
                        dest[destpos] = (byte)(made + MAGIC_BYTE);
                        destpos++;
                    }
                    else
                    {
                        if (destpos < destlen - 1)
                        {
                            dest[destpos] = (byte)(made + MAGIC_BYTE);
                            dest[destpos + 1] = (byte)(rest + MAGIC_BYTE);
                            destpos += 2;
                        }
                        else
                        {
                            dest[destpos] = (byte)(made + MAGIC_BYTE);
                            destpos++;
                        }
                        restcount = 0;
                        rest = 0;
                    }
                }
                if (restcount > 0)
                {
                    dest[destpos] = (byte)(rest + MAGIC_BYTE);
                    destpos++;
                }
                dest[destpos] = 0;
            }
            catch
            {
                // 原实现同样吞掉异常
            }
        }

        // ------------------------------------------------------------------
        // procedure Decode6BitBuf (source: string; buf: PChar; buflen: integer);
        // ------------------------------------------------------------------
        private static void Decode6BitBuf(string source, byte[] buf, int buflen)
        {
            int i, len, bitpos, madebit, bufpos;
            byte ch, tmp, _byte;

            try
            {
                len = source.Length;
                bitpos = 2;
                madebit = 0;
                bufpos = 0;
                tmp = 0;
                for (i = 0; i < len; i++)
                {
                    if ((int)source[i] - MAGIC_BYTE >= 0)
                        ch = (byte)(source[i] - MAGIC_BYTE);
                    else
                    {
                        bufpos = 0;
                        break;
                    }

                    if (bufpos >= buflen) break;

                    if ((madebit + 6) >= 8)
                    {
                        _byte = (byte)(tmp | ((ch & 0x3F) >> (6 - bitpos)));
                        buf[bufpos] = _byte;
                        bufpos++;
                        madebit = 0;
                        if (bitpos < 6) bitpos += 2;
                        else
                        {
                            bitpos = 2;
                            continue;
                        }
                    }

                    tmp = (byte)((byte)(ch << bitpos) & Masks[bitpos]);
                    madebit += 8 - bitpos;
                }
                buf[bufpos] = 0;
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------
        // function DecodeMessage (str: string): TDefaultMessage;
        // ------------------------------------------------------------------
        public static Grobal2.TDefaultMessage DecodeMessage(string str)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(str, EncBuf, 1024);
                return Grobal2.ReadDefaultMessage(EncBuf, 0);
            }
        }

        // ------------------------------------------------------------------
        // function DecodeString (str: string): string;
        // ------------------------------------------------------------------
        public static string DecodeString(string str)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(str, EncBuf, Grobal2.BUFFERSIZE);
                return Grobal2.StrPas(EncBuf, 0);   // StrPas(EncBuf)
            }
        }

        // ------------------------------------------------------------------
        // procedure DecodeBuffer (src: string; buf: PChar; bufsize: integer);
        // ------------------------------------------------------------------
        public static void DecodeBuffer(string src, byte[] buf, int bufsize)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(src, EncBuf, Grobal2.BUFFERSIZE);
                Array.Copy(EncBuf, 0, buf, 0, bufsize);   // Move(EncBuf^, buf^, bufsize)
            }
        }

        // ------------------------------------------------------------------
        // function EncodeMessage (smsg: TDefaultMessage): string;
        // ------------------------------------------------------------------
        public static string EncodeMessage(in Grobal2.TDefaultMessage smsg)
        {
            lock (CSEncode)
            {
                Grobal2.WriteDefaultMessage(TempBuf, 0, smsg);   // Move(smsg, TempBuf^, 12)
                Encode6BitBuf(TempBuf, 0, Grobal2.DEFAULT_MSG_SIZE, EncBuf, 1024);
                return Grobal2.StrPas(EncBuf, 0);                // StrPas(EncBuf)
            }
        }

        // ------------------------------------------------------------------
        // function EncodeString (str: string): string;
        // ------------------------------------------------------------------
        public static string EncodeString(string str)
        {
            lock (CSEncode)
            {
                byte[] b = Ansi.GetBytes(str);
                Encode6BitBuf(b, 0, b.Length, EncBuf, Grobal2.BUFFERSIZE);
                return Grobal2.StrPas(EncBuf, 0);
            }
        }

        // ------------------------------------------------------------------
        // function EncodeBuffer (buf: pChar; bufsize: integer): string;
        // ------------------------------------------------------------------
        public static string EncodeBuffer(byte[] buf, int bufsize)
        {
            lock (CSEncode)
            {
                if (bufsize < Grobal2.BUFFERSIZE)
                {
                    Array.Copy(buf, 0, TempBuf, 0, bufsize);
                    Encode6BitBuf(TempBuf, 0, bufsize, EncBuf, Grobal2.BUFFERSIZE);
                    return Grobal2.StrPas(EncBuf, 0);
                }
                return "";
            }
        }
    }
}
