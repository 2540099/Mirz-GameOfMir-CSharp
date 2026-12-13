using System;

namespace LoginGate.Common
{
    /// <summary>
    /// EDCode.pas 的 1:1 移植（6bit 编码 / 解码）。
    ///
    /// 编码规则【事实】：字节流按 6 位一段、加 $3C 偏移输出，字符范围 $3C..$7B，
    /// 因此不会出现 '#'($23)、'!'($21)、'*'($2A)。
    /// </summary>
    public static class EDCode
    {
        private const byte MAGIC_BYTE = 0x3C;

        // Decode6BitBuf 中的 Masks: array[2..6] of byte = ($FC, $F8, $F0, $E0, $C0)
        // 注意是 array[2..6]，下标 2..6 依次为 FC F8 F0 E0 C0；实际用到 bitpos=2/4/6 -> FC/F0/C0。
        private static readonly byte[] Masks =
        {
            0x00, 0x00,             // [0], [1] 占位
            0xFC, 0xF8, 0xF0, 0xE0, 0xC0,   // [2..6]
        };

        private static readonly object CSEncode = new object();
        private static readonly byte[] EncBuf = new byte[10240 + 100];
        private static readonly byte[] TempBuf = new byte[10240];

        // procedure Encode6BitBuf (src, dest: PChar; srclen, destlen: integer);
        private static void Encode6BitBuf(byte[] src, int srcOff, int srclen, byte[] dest, int destlen)
        {
            int destpos;
            byte made, ch, rest;
            int restcount;

            try
            {
                restcount = 0;
                rest = 0;
                destpos = 0;
                for (int i = 0; i < srclen; i++)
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
            }
        }

        // procedure Decode6BitBuf (source: string; buf: PChar; buflen: integer);
        private static void Decode6BitBuf(string source, byte[] buf, int buflen)
        {
            int bitpos, madebit, bufpos;
            byte ch, tmp, _byte;

            try
            {
                int len = source.Length;
                bitpos = 2;
                madebit = 0;
                bufpos = 0;
                tmp = 0;
                for (int i = 0; i < len; i++)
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
                bufpos = 0;
            }
        }

        /// <summary>公开的 Decode6BitBuf，用于调试。</summary>
        public static void Decode6BitBufPublic(string source, byte[] buf, int buflen)
        {
            Decode6BitBuf(source, buf, buflen);
        }

        public static TDefaultMessage DecodeMessage(string str)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(str, EncBuf, 1024);
                return ReadDefaultMessage(EncBuf, 0);
            }
        }

        public static string DecodeString(string str)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(str, EncBuf, Grobal2.BUFFERSIZE);
                return StrPas(EncBuf, 0);
            }
        }

        public static void DecodeBuffer(string src, byte[] buf, int bufsize)
        {
            lock (CSEncode)
            {
                Decode6BitBuf(src, EncBuf, Grobal2.BUFFERSIZE);
                Array.Copy(EncBuf, 0, buf, 0, bufsize);
            }
        }

        public static string EncodeMessage(TDefaultMessage smsg)
        {
            lock (CSEncode)
            {
                WriteDefaultMessage(TempBuf, 0, smsg);
                Encode6BitBuf(TempBuf, 0, 12, EncBuf, 1024);
                return StrPas(EncBuf, 0);
            }
        }

        public static string EncodeString(string str)
        {
            lock (CSEncode)
            {
                byte[] b = Compat.Ansi.GetBytes(str);
                Encode6BitBuf(b, 0, b.Length, EncBuf, Grobal2.BUFFERSIZE);
                return StrPas(EncBuf, 0);
            }
        }

        public static string EncodeBuffer(byte[] buf, int bufsize)
        {
            lock (CSEncode)
            {
                if (bufsize < Grobal2.BUFFERSIZE)
                {
                    Array.Copy(buf, 0, TempBuf, 0, bufsize);
                    Encode6BitBuf(TempBuf, 0, bufsize, EncBuf, Grobal2.BUFFERSIZE);
                    return StrPas(EncBuf, 0);
                }
                return "";
            }
        }

        // ---- 结构体小端读写（等价 Move） ----
        /// <summary>写入 TMsgHeader（20 字节，等价于 Move(hdr, dst[offset], sizeof(TMsgHeader))）。</summary>
        public static void WriteMsgHeader(byte[] dst, int offset, TMsgHeader h)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 0), h.Code);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 4), h.SNumber);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 8), h.UserGateIndex);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 10), h.Ident);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 12), h.UserListIndex);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 14), h.temp);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 16), h.length);
        }

        public static void WriteDefaultMessage(byte[] dst, int offset, TDefaultMessage m)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 0), m.Recog);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 4), m.Ident);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 6), m.Param);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 8), m.Tag);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 10), m.Series);
        }

        public static TDefaultMessage ReadDefaultMessage(byte[] src, int offset)
        {
            TDefaultMessage m;
            m.Recog = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(offset + 0));
            m.Ident = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 4));
            m.Param = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 6));
            m.Tag = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 8));
            m.Series = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 10));
            return m;
        }

        /// <summary>StrPas：读到第一个 #0 为止。</summary>
        public static string StrPas(byte[] buf, int offset)
        {
            if (buf == null || offset >= buf.Length) return "";
            int end = offset;
            while (end < buf.Length && buf[end] != 0) end++;
            return Compat.Ansi.Latin1.GetString(buf, offset, end - offset);
        }
    }
}
