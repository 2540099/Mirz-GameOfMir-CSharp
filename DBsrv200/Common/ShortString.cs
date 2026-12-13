using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace DBServer.Common
{
    // ======================================================================
    // Delphi 短字符串 string[N] 的等价类型（从 M2 项目复制，1:1 对齐）。
    // 1 字节长度 + N 字节字符，共 N+1 字节。
    // ======================================================================

    [InlineArray(3)] public struct Bytes3 { private byte _e0; }
    [InlineArray(10)] public struct Bytes10 { private byte _e0; }
    [InlineArray(12)] public struct Bytes12 { private byte _e0; }
    [InlineArray(13)] public struct Bytes13 { private byte _e0; }
    [InlineArray(14)] public struct Bytes14 { private byte _e0; }
    [InlineArray(15)] public struct Bytes15 { private byte _e0; }
    [InlineArray(16)] public struct Bytes16 { private byte _e0; }
    [InlineArray(20)] public struct Bytes20 { private byte _e0; }
    [InlineArray(21)] public struct Bytes21 { private byte _e0; }
    [InlineArray(24)] public struct Bytes24 { private byte _e0; }
    [InlineArray(28)] public struct Bytes28 { private byte _e0; }
    [InlineArray(30)] public struct Bytes30 { private byte _e0; }
    [InlineArray(40)] public struct Bytes40 { private byte _e0; }
    [InlineArray(88)] public struct Bytes88 { private byte _e0; }
    [InlineArray(96)] public struct Bytes96 { private byte _e0; }
    [InlineArray(176)] public struct Bytes176 { private byte _e0; }

    public static class ShortStringHelper
    {
        public static string Read(Span<byte> data, byte len)
        {
            int n = len > data.Length ? data.Length : len;
            return Encoding.Latin1.GetString(data.Slice(0, n));
        }

        public static byte Write(Span<byte> data, string value)
        {
            data.Clear();
            byte[] b = Encoding.Latin1.GetBytes(value ?? "");
            int n = b.Length > data.Length ? data.Length : b.Length;
            b.AsSpan(0, n).CopyTo(data);
            return (byte)n;
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString10
    {
        public byte Length;
        public Bytes10 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString12
    {
        public byte Length;
        public Bytes12 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString14
    {
        public byte Length;
        public Bytes14 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString15
    {
        public byte Length;
        public Bytes15 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString16
    {
        public byte Length;
        public Bytes16 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString20
    {
        public byte Length;
        public Bytes20 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString30
    {
        public byte Length;
        public Bytes30 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString88
    {
        public byte Length;
        public Bytes88 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ShortString96
    {
        public byte Length;
        public Bytes96 Data;
        public string Value
        {
            get => ShortStringHelper.Read(Data, Length);
            set => Length = ShortStringHelper.Write(Data, value);
        }
        public override string ToString() => Value;
    }
}
