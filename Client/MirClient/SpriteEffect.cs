using System;
using Microsoft.Xna.Framework;

namespace MirClient;

/// <summary>
/// 台湾 <c>cliUtil.pas@17</c> <c>TColorEffect = (ceNone, ceGrayScale, ceBright, ceBlack, ceWhite,
/// ceRed, ceGreen, ceBlue, ceYellow, ceFuchsia)</c> —— 绘制角色时按状态位选中的调色板变换档。
/// <para>
/// 原文用法：<c>Actor.pas@1601-1633 GetDrawEffectValue</c> 每帧算一次 ceff，
/// <c>THumActor.DrawChr@3022</c> 取它、<c>@3036</c>（身体）与 <c>@3038</c>（头发）都按它上色，
/// 武器层固定传 <c>ceNone</c>（<c>@3030/@3042</c>）。
/// </para>
/// </summary>
public enum ColorEffect
{
    None = 0,
    GrayScale,
    Bright,
    Black,
    White,
    Red,
    Green,
    Blue,
    Yellow,
    Fuchsia,
}

/// <summary>
/// <see cref="ColorEffect"/> 的逐像素实现，算式逐行照抄台湾
/// <c>cliUtil.pas@240-430 BuildColorLevels(ctable)</c>。
/// <para>
/// 原文做的是「256 色调色板索引替换」：先按算式算出目标 RGB，再 <c>for j:=1 to 255</c>
/// 在真实调色板里找最接近的一项（<c>MinDif := 768; ColDif := |Δr|+|Δg|+|Δb|</c>），
/// 存成 <c>xxxColorLevel[i] := MatchColor</c>；绘制时 <c>DrawEffect@1143-1166</c> 逐字节
/// <c>al := peff[idx]</c> 把索引换掉。本地纹理已是 32 位 RGBA（见 <c>WilLibrary.CreateTexture</c>），
/// 直接对 RGB 应用同一算式即等价，且不受原 256 色量化误差影响。
/// </para>
/// <para>
/// 细节：<c>del var / 3</c> 是整数除法；Delphi <c>Round</c> 与 C# <c>Math.Round</c> 同为银行家舍入（.5 取偶），
/// 所以两边的取整结果逐值一致。原文对索引 0 单独置 0（透明色），本地对应「alpha=0 的像素不参与变换」。
/// </para>
/// </summary>
public static class SpriteEffect
{
    public static Color Apply(Color c, ColorEffect eff)
    {
        if (eff == ColorEffect.None) return c;
        // 预乘纹理里透明像素是 (0,0,0,0)；染色必须保持全 0，否则 AlphaBlend 下会渗出黑边
        if (c.A == 0) return c;

        int r = c.R, g = c.G, b = c.B;
        int n = (r + g + b) / 3;          // @269/@290/@311/@332/@357/@381/@403/@424：n := (R+G+B) div 3

        switch (eff)
        {
            case ColorEffect.Bright:      // @246-265：R,G,B 各 _MIN(Round(x * 1.3), 255)
                r = Math.Min(255, (int)Math.Round(r * 1.3));
                g = Math.Min(255, (int)Math.Round(g * 1.3));
                b = Math.Min(255, (int)Math.Round(b * 1.3));
                break;

            case ColorEffect.GrayScale:   // @266-286：R := n; G := n; B := n
                r = g = b = n;
                break;

            case ColorEffect.Black:       // @287-307：n := Round((R+G+B)/3 * 0.6); R := G := B := n
                r = g = b = (int)Math.Round(n * 0.6);
                break;

            case ColorEffect.White:       // @308-328：n := _MIN(Round((R+G+B)/3 * 1.6), 255); R := G := B := n
                r = g = b = Math.Min(255, (int)Math.Round(n * 1.6));
                break;

            case ColorEffect.Red:         // @329-349：R := n; G := 0; B := 0
                r = n; g = 0; b = 0;
                break;

            case ColorEffect.Green:       // @350-377：R := 0; G := n; B := 0
                r = 0; g = n; b = 0;
                break;

            case ColorEffect.Yellow:      // @378-398：R := n; G := n; B := 0
                r = n; g = n; b = 0;
                break;

            case ColorEffect.Blue:        // @399-420：R := 0; G := 0; B := n
                r = 0; g = 0; b = n;
                break;

            case ColorEffect.Fuchsia:     // @421-441：R := n; G := 0; B := n
                r = n; g = 0; b = n;
                break;
        }

        return new Color(r, g, b, c.A);
    }
}
