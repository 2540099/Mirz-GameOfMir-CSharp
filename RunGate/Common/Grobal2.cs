using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace RunGate.Common
{
    /// <summary>
    /// Grobal2.pas 的移植（只包含 RunGate 实际引用的常量与结构）。
    ///
    /// 原始声明（Grobal2.pas）：
    ///   TMsgHeader = record
    ///      Code: integer;         // $aa55aa55
    ///      SNumber: integer;      // socket number
    ///      UserGateIndex: word;   // Gate 侧的 Index
    ///      Ident: word;
    ///      UserListIndex: word;   // 服务器侧的 UserList Index
    ///      temp: word;
    ///      length: integer;       // body 字节数（可为负数：短消息）
    ///   end;
    ///
    ///   TDefaultMessage = record
    ///      Recog: integer;  Ident: word;  Param: word;  Tag: word;  Series: word;
    ///   end;
    ///
    /// 编译开关 RunGate.cfg 为 "-$A+"（记录字段对齐打开），
    /// 因此 sizeof(TMsgHeader)=20、sizeof(TDefaultMessage)=12（【事实】，按字段布局计算）。
    /// </summary>
    public static class Grobal2
    {
        // ---- Grobal2.pas 常量 ----
        public const int DEFBLOCKSIZE = 16;      // Grobal2.pas: DEFBLOCKSIZE = 16
        public const int BUFFERSIZE = 10000;     // Grobal2.pas: BUFFERSIZE = 10000

        public const int CM_SAY = 3030;          // Grobal2.pas: CM_SAY = 3030

        public const int GM_OPEN = 1;            // 服务端 <-> 网关
        public const int GM_CLOSE = 2;
        public const int GM_CHECKSERVER = 3;     // 服务器安全检查
        public const int GM_CHECKCLIENT = 4;     // 客户端安全检查
        public const int GM_DATA = 5;
        public const int GM_SERVERUSERINDEX = 6;
        public const int GM_RECEIVE_OK = 7;
        public const int GM_TEST = 20;

        // ---- sizeof ----
        public const int MSG_HEADER_SIZE = 20;      // sizeof(TMsgHeader)
        public const int DEFAULT_MSG_SIZE = 12;     // sizeof(TDefaultMessage)

        /// <summary>Delphi 的 $aa55aa55 魔数（按 longword 比较）。</summary>
        public const uint MSG_CODE = 0xAA55AA55;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct TMsgHeader
        {
            public int Code;
            public int SNumber;
            public ushort UserGateIndex;
            public ushort Ident;
            public ushort UserListIndex;
            public ushort temp;
            public int Length;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct TDefaultMessage
        {
            public int Recog;
            public ushort Ident;
            public ushort Param;
            public ushort Tag;
            public ushort Series;
        }

        // ------------------------------------------------------------------
        // Move 的等价实现：显式小端读写，避免依赖运行时的结构体布局。
        // ------------------------------------------------------------------

        public static void WriteMsgHeader(byte[] dst, int offset, in TMsgHeader h)
        {
            BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 0), h.Code);
            BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 4), h.SNumber);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 8), h.UserGateIndex);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 10), h.Ident);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 12), h.UserListIndex);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 14), h.temp);
            BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 16), h.Length);
        }

        public static TMsgHeader ReadMsgHeader(byte[] src, int offset)
        {
            TMsgHeader h;
            h.Code = BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(offset + 0));
            h.SNumber = BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(offset + 4));
            h.UserGateIndex = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 8));
            h.Ident = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 10));
            h.UserListIndex = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 12));
            h.temp = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 14));
            h.Length = BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(offset + 16));
            return h;
        }

        public static void WriteDefaultMessage(byte[] dst, int offset, in TDefaultMessage m)
        {
            BinaryPrimitives.WriteInt32LittleEndian(dst.AsSpan(offset + 0), m.Recog);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 4), m.Ident);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 6), m.Param);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 8), m.Tag);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.AsSpan(offset + 10), m.Series);
        }

        public static TDefaultMessage ReadDefaultMessage(byte[] src, int offset)
        {
            TDefaultMessage m;
            m.Recog = BinaryPrimitives.ReadInt32LittleEndian(src.AsSpan(offset + 0));
            m.Ident = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 4));
            m.Param = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 6));
            m.Tag = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 8));
            m.Series = BinaryPrimitives.ReadUInt16LittleEndian(src.AsSpan(offset + 10));
            return m;
        }

        /// <summary>
        /// StrPas 的等价实现：从 offset 起读到第一个 #0 为止。
        /// 【推断】原代码的 PChar 没有长度信息，这里以缓冲区末尾为上界（原缓冲区同样是
        /// 本次 read 的完整报文区域，正常情况下 #0 一定落在报文内）。
        /// </summary>
        public static string StrPas(byte[] buf, int offset)
        {
            if (buf == null || offset >= buf.Length) return "";
            int end = offset;
            while (end < buf.Length && buf[end] != 0) end++;
            return Ansi.Latin1.GetString(buf, offset, end - offset);
        }
    }

    /// <summary>
    /// Delphi AnsiString 的字节语义适配。
    ///
    /// 【事实】原程序是 Delphi 7 AnsiString 程序：Length 返回字节数，Copy/Pos 都按字节操作，
    /// Socket 收发的也是原始 ANSI 字节。为了 1:1 复刻这些语义，本移植把所有网络串统一按
    /// Latin-1（ISO-8859-1，1 字节 &lt;-&gt; 1 字符）映射为 C# string：
    ///   - s.Length            == Delphi Length(s)（字节数）
    ///   - s.Substring         == Delphi Copy
    ///   - s.IndexOf           == Delphi Pos
    ///   - (int)s[i]           == byte(s[i+1])
    /// 这样 6bit 编解码、'#'/'!' 分帧、中文（双字节）处理都与原件逐字节一致。
    /// </summary>
    public static class Ansi
    {
        public static readonly System.Text.Encoding Latin1 = System.Text.Encoding.Latin1;

        /// <summary>等价于取 @s[1] 起的 Length(s) 个字节。</summary>
        public static byte[] GetBytes(string s)
        {
            if (s == null) return Array.Empty<byte>();
            return Latin1.GetBytes(s);
        }

        /// <summary>等价于取 @s[1] 起的 Length(s)+1 个字节（含结尾 #0）。</summary>
        public static byte[] GetBytesWithNul(string s)
        {
            if (s == null) return new byte[1];
            byte[] b = new byte[s.Length + 1];
            Latin1.GetBytes(s, 0, s.Length, b, 0);
            return b;
        }
    }
}
