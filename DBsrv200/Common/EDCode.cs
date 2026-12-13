using System;
using System.Text;

namespace DBServer.Common
{
    /// <summary>
    /// EDcode.pas — 1:1 移植
    ///
    /// 台湾原版不是 Base64：它把输入按位流每 6 bit 切一段，
    /// 输出字符 = 6bit 值 + $3C（字符集 $3C..$7B），无填充、无 3 字节分组。
    /// 12 字节的 TDefaultMessage 编出来正好 16 字符（DEFBLOCKSIZE = 16 即由此而来）。
    ///
    /// 缓冲区上限：BUFFERSIZE = 10000（Grobal2.pas:1690）
    /// </summary>
    public static class EDCode
    {
        /// <summary>Grobal2.pas:1690  BUFFERSIZE = 10000</summary>
        public const int BUFFERSIZE = 10000;

        /// <summary>EDcode.pas:24  MAGIC_BYTE = $3C</summary>
        public const int MAGIC_BYTE = 0x3C;

        // Decode6BitBuf 的 Masks: array[2..6] of byte = ($FC, $F8, $F0, $E0, $C0)
        static readonly byte[] Masks = new byte[] { 0xFC, 0xF8, 0xF0, 0xE0, 0xC0 };

        /// <summary>
        /// EDcode.pas:26 Encode6BitBuf (src, dest: PChar; srclen, destlen: integer)
        /// 返回编码后的字节序列（不含结尾 #0）
        /// </summary>
        public static byte[] Encode6BitBuf(byte[] src, int srclen, int destlen)
        {
            byte[] dest = new byte[destlen + 2];
            int restcount = 0;
            int rest = 0;
            int destpos = 0;

            for (int i = 0; i < srclen; i++)
            {
                if (destpos >= destlen) break;
                int ch = src[i];
                int made = (rest | (ch >> (2 + restcount))) & 0x3F;
                rest = ((ch << (8 - (2 + restcount))) >> 2) & 0x3F;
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

            byte[] r = new byte[destpos];
            Array.Copy(dest, r, destpos);
            return r;
        }

        /// <summary>
        /// EDcode.pas:68 Decode6BitBuf (source: string; buf: PChar; buflen: integer)
        /// 返回解出的原始字节（buf 中前有效字节）
        /// </summary>
        public static byte[] Decode6BitBuf(byte[] source, int buflen)
        {
            byte[] buf = new byte[Math.Max(buflen, 1) + 1];
            int len = source.Length;
            int bitpos = 2;
            int madebit = 0;
            int bufpos = 0;
            int tmp = 0;

            for (int i = 0; i < len; i++)
            {
                int code = source[i] - MAGIC_BYTE;
                if (code < 0)
                {
                    bufpos = 0;
                    break;
                }
                int ch = code;

                if (bufpos >= buflen) break;

                if ((madebit + 6) >= 8)
                {
                    int _byte = tmp | ((ch & 0x3F) >> (6 - bitpos));
                    buf[bufpos] = (byte)(_byte & 0xFF);
                    bufpos++;
                    madebit = 0;
                    if (bitpos < 6)
                    {
                        bitpos += 2;
                    }
                    else
                    {
                        bitpos = 2;
                        continue;
                    }
                }

                tmp = ((ch << bitpos) & 0xFF) & Masks[bitpos - 2];
                madebit += 8 - bitpos;
            }

            byte[] r = new byte[bufpos];
            Array.Copy(buf, r, Math.Min(bufpos, buf.Length));
            return r;
        }

        // ---------------------------------------------------------------
        // 以下方法保持与原 C# 版相同的签名，内部改为台湾 6-bit 实现
        // ---------------------------------------------------------------

        /// <summary>EDcode.pas:164  EncodeString (str: string): string</summary>
        public static string EncodeString(string s)
        {
            if (s == null) return "";
            byte[] src = Encoding.Latin1.GetBytes(s);
            return Encoding.Latin1.GetString(Encode6BitBuf(src, src.Length, BUFFERSIZE));
        }

        /// <summary>EDcode.pas:128  DecodeString (str: string): string</summary>
        public static string DecodeString(string s)
        {
            if (s == null) return "";
            byte[] enc = Encoding.Latin1.GetBytes(s);
            byte[] raw = Decode6BitBuf(enc, BUFFERSIZE);
            return Encoding.Latin1.GetString(raw);
        }

        /// <summary>EDcode.pas:176  EncodeBuffer (buf: pChar; bufsize: integer): string</summary>
        public static byte[] EncodeBuffer(byte[] buf)
        {
            if (buf == null || buf.Length == 0) return new byte[0];
            return Encode6BitBuf(buf, buf.Length, BUFFERSIZE);
        }

        /// <summary>EDcode.pas:139  DecodeBuffer (src: string; buf: PChar; bufsize: integer)</summary>
        public static byte[] DecodeBuffer(string encoded, int expectedLen)
        {
            if (encoded == null) return new byte[0];
            byte[] enc = Encoding.Latin1.GetBytes(encoded);
            byte[] raw = Decode6BitBuf(enc, BUFFERSIZE);
            if (expectedLen <= 0 || raw.Length <= expectedLen) return raw;
            byte[] r = new byte[expectedLen];
            Array.Copy(raw, r, expectedLen);
            return r;
        }

        /// <summary>保留原签名：编码字节数组 -> 编码后的字符串</summary>
        public static string EncodeBufferToBase64(byte[] buf)
        {
            return Encoding.Latin1.GetString(EncodeBuffer(buf));
        }

        /// <summary>保留原签名</summary>
        public static string EncodeBufferToString(byte[] buf)
        {
            return Encoding.Latin1.GetString(EncodeBuffer(buf));
        }

        /// <summary>保留原签名：输入已编码字节，返回解出的字符串</summary>
        public static string DecodeBuffer(byte[] buf)
        {
            if (buf == null || buf.Length == 0) return "";
            return Encoding.Latin1.GetString(Decode6BitBuf(buf, BUFFERSIZE));
        }
    }
}
