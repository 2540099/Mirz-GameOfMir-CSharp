namespace MirClient;

/// <summary>
/// 台湾 <c>Grobal2.pas @1732-1779</c> 的 Feature 位打包，1:1 直译。
///
/// <c>Feature: Longint</c>（32 位）按字节拆成四段，四个拆位函数原文：
/// <code>
/// 1746 function RACEfeature (feature: Longint): byte;   Result := LOBYTE (LOWORD (feature));  // bit 0-7
/// 1751 function WEAPONfeature (feature: Longint): byte; Result := HIBYTE (LOWORD (feature));  // bit 8-15
/// 1756 function HAIRfeature (feature: Longint): byte;   Result := LOBYTE (HIWORD (feature));  // bit 16-23
/// 1761 function DRESSfeature (feature: Longint): byte;  Result := HIBYTE (HIWORD (feature));  // bit 24-31
/// 1766 function APPRfeature (feature: Longint): word;   Result := HIWORD (feature);           // bit 16-31
/// </code>
/// 注意 RACE 与 APPR 的分工：`Race = 0` 是 human（走 Hum/Hair/Weapon 三层），
/// 其余种族（怪物 / NPC）不用 hair/dress/weapon，改用 `APPRfeature` 的 16 位外观字（`Actor.pas @1490-1493`）。
///
/// 打包函数（`@1771-1779`）：
/// <code>
/// MakeFeature(race, dress, weapon, face)  = MakeLong(MakeWord(race, weapon), MakeWord(face, dress))
/// MakeFeatureAp(race, state, appear)      = MakeLong(MakeWord(race, state), appear)
/// </code>
/// `MakeWord(a, b)` = `a or (b shl 8)`、`MakeLong(lo, hi)` = `lo or (hi shl 16)` ——
/// 所以 `face`（发型）落在 bit 16-23，`dress` 落在 bit 24-31，与拆位函数一一对应。
/// </summary>
public static class FeatureBits
{
    /// <summary>`@1746-1749` RACEfeature = LOBYTE(LOWORD) → bit 0-7。human = 0</summary>
    public static byte Race(int f) => (byte)(f & 0xFF);

    /// <summary>`@1751-1754` WEAPONfeature = HIBYTE(LOWORD) → bit 8-15（Weapon.wil 外观号，>=2 才画）</summary>
    public static byte Weapon(int f) => (byte)((f >> 8) & 0xFF);

    /// <summary>`@1756-1759` HAIRfeature = LOBYTE(HIWORD) → bit 16-23（Hair.wil 发型号）</summary>
    public static byte Hair(int f) => (byte)((f >> 16) & 0xFF);

    /// <summary>`@1761-1764` DRESSfeature = HIBYTE(HIWORD) → bit 24-31（Hum.wil 衣服套号）</summary>
    public static byte Dress(int f) => (byte)((f >> 24) & 0xFF);

    /// <summary>`@1766-1769` APPRfeature = HIWORD → bit 16-31（怪物外观字 = hair | dress）</summary>
    public static ushort Appr(int f) => (ushort)((f >> 16) & 0xFFFF);

    /// <summary>`@1771-1774` MakeFeature(race, dress, weapon, face)</summary>
    public static int Make(byte race, byte dress, byte weapon, byte face)
        => (race | (weapon << 8)) | ((face | (dress << 8)) << 16);

    /// <summary>`@1776-1779` MakeFeatureAp(race, state, appear)</summary>
    public static int MakeAp(byte race, byte state, ushort appear)
        => (race | (state << 8)) | ((int)appear << 16);
}
