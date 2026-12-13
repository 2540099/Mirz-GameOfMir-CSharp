using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MirClient
{
    /// <summary>magiceff.pas@82-86 TMagicType（15 项，0..14）</summary>
    public enum MagicType
    {
        mtReady = 0,
        mtFly,
        mtExplosion,
        mtFlyAxe,
        mtFireWind,
        mtFireGun,
        mtLightingThunder,
        mtThunder,
        mtExploBujauk,
        mtBujaukGroundEffect,
        mtKyulKai,
        mtFlyArrow,
        mtFireBall,
        mtGroundEffect,
        mtFireThunder,
    }

    /// <summary>
    /// 台湾 magiceff.pas 全部特效类的等价实现（一个类 + Kind 分派，代替原文的 13 个子类）。
    ///
    /// 逐条对应：
    ///   TMagicEff          mtReady / mtFly / mtExplosion / mtGroundEffect
    ///   TFlyingAxe         mtFlyAxe（普通绘制，ReadyFrame=65）
    ///   TFlyingArrow       mtFlyArrow（FlyImageBase+Dir16，落点 -46）
    ///   TFlyingFireBall    mtFireBall（FlyImageBase+tdir*10）
    ///   TFireGunEffect     mtFireGun（930，6 节点拖尾）
    ///   TThuderEffect      mtThunder(10) / mtFireThunder(140)，ImgLib=WMagic2，画 EffectBase+curframe
    ///   TLightingThunder   mtLightingThunder（970，curframe<6 时画在施法者身上）
    ///   TExploBujaukEffect mtExploBujauk（1160，爆炸 1360/1540）
    ///   TBujaukGroundEffect mtBujaukGroundEffect（1160，爆炸 +16*10 / +18*10）
    ///   TNormalDrawEffect  NE_HEARTPALP（见 Game1 的 SpawnNormalEffect）
    ///
    /// 有意简化（只影响曲线与实现手法，不影响帧基址/帧数/帧时/落点/形状/图库）：
    ///   1. 原文 firedisX/Y 的「10 分逼近」加速曲线，本地替换成按固定时长(900ms)线性插值；
    ///      落点与飞行直线一致，只是速度分布均匀。
    ///   2. 原文用屏幕坐标 + FireMyselfX 补偿相机；本地每帧由相机重算屏幕坐标（等价）。
    ///   3. DrawBlend(...,1) = 加法提亮 → BlendState.Additive；surface.Draw → 普通混合。
    /// </summary>
    public sealed class MagicEff
    {
        // ---- magiceff.pas@10-29 常量 ----
        public const int MG_READY = 10;
        public const int MG_FLY = 6;
        public const int MG_EXPLOSION = 10;
        public const int READYTIME = 120;
        public const int EXPLOSIONTIME = 100;
        public const int FLYBASE = 10;
        public const int EXPLOSIONBASE = 170;
        public const int FLYOMAAXEBASE = 447;
        public const int THORNBASE = 2967;
        public const int ARCHERBASE = 2607;
        public const int ARCHERBASE2 = 272;
        public const int FLYFORSEC = 500;
        public const int FIREGUNFRAME = 6;
        public const int MAXEFFECT = 36;
        public const int MAXHITEFFECT = 6;

        /// <summary>magiceff.pas@30-67 EffectBase[0..35]（1-based 魔法编号查 编号-1）</summary>
        public static readonly int[] EffectBaseTab =
        {
              0,     200,   400,   600,     0,   900,   920,   940,
             20,     940,   940,   940,     0,  1380,  1500,  1520,
            940,    1560,  1590,  1620,  1650,  1680,     0,     0,
              0,    3960,  1790,     0,  3880,  3920,  3840,     0,
             40,     130,   160,   190
        };

        /// <summary>magiceff.pas@69-76 HitEffectBase[0..5]（mtype=1 打击光效；编号 5 用 Magic2）</summary>
        public static readonly int[] HitEffectBaseTab = { 800, 1410, 1700, 3480, 3390, 40 };

        // ---- 状态 ----
        public bool Active = true;
        public int ServerMagicId;          // 原文 ServerMagicId：111 = 不去重
        public MagicType Type = MagicType.mtFly;
        public WilLibrary ImgLib;          // Magic.wil / Magic2.wil / Mon21.wil
        public int EffectBase;             // 飞行帧基址
        public int MagExplosionBase;       // 爆炸帧基址
        public int Dir16;                  // 16 向（原文 GetFlyDirection16）
        public int OldDir16;               // 上一帧 16 向（magiceff.pas@426 初值 = Dir16，@533 每帧更新）
        public int Light = 1;

        public int FireGx, FireGy;         // 起点格
        public int TargetGx, TargetGy;     // 目标格（格坐标，每帧换屏幕）

        public float FlyX, FlyY;           // 当前屏幕坐标（格左上）
        public float Fx, Fy, Tx, Ty;       // 起终点屏幕坐标（每帧重算）

        public bool Repeat;                // 原文 Repetition
        public bool Fixed;                 // 原文 FixedEffect
        public int Start, Frame, CurFrame, ExplosionFrame;
        public int NextFrameTime = 50;
        public long BornMs, StepMs, FlyMs;
        public float FlyDurMs = 900f;
        public int PrevDisX = 99999, PrevDisY = 99999;

        public int FlyImageBase = FLYOMAAXEBASE;   // TFlyingAxe
        public int ReadyFrame = 65;
        public int MagicNumber;                    // TBujaukGroundEffect 用（11 付 / 其它规）

        // TFireGunEffect 拖尾（6 节点）
        public int[] NodeX = new int[FIREGUNFRAME];
        public int[] NodeY = new int[FIREGUNFRAME];
        public int[] NodeNum = new int[FIREGUNFRAME];
        public bool OutOfOil;
        public long FireTimeMs;

        /// <summary>magiceff.pas@314-390 的 mtype → start/frame/FixedEffect/ExplosionFrame/ImgLib 映射</summary>
        public void ApplyCreateTable(MagicType mtype)
        {
            Type = mtype;
            Start = 0;
            CurFrame = 0;
            switch (mtype)
            {
                case MagicType.mtReady:
                    // 台湾原文 magiceff.pas@315-317 是空 case，Frame 保持对象默认 0 → 不绘制。
                    // 剑术的 TDefMagic.EffectType = 0 = mtReady（ClMain.pas@2062 就是拿 EffectType=0
                    // 判剑术路径），所以台湾客户端的战士技能本来就不产生 magiceff 光效；
                    // 施法时看到的只有举手动作 + MagLight 光晕（Actor.pas@2988-2997）。
                    // 之前本地把这里改成 Frame = MG_READY 自播，画出来的是 Magic.wil 里
                    // EffectBase[Effect-1] 段的无关帧（烈火「特效不对」就是这么来的），已回退。
                    Frame = 0;
                    break;
                case MagicType.mtFly:
                case MagicType.mtExploBujauk:
                case MagicType.mtBujaukGroundEffect:
                    Frame = MG_FLY;            // 6
                    Fixed = false;
                    Repeat = true;             // Recusion 由调用方覆盖
                    ExplosionFrame = MG_EXPLOSION;
                    break;
                case MagicType.mtFireBall:
                    Frame = MG_FLY;
                    Fixed = false;
                    Repeat = true;
                    ExplosionFrame = 1;
                    break;
                case MagicType.mtGroundEffect:
                    Frame = 20;
                    Fixed = true;
                    Repeat = false;
                    ExplosionFrame = 20;
                    // ImgLib := WMon21Img（由调用方设置）
                    break;
                case MagicType.mtExplosion:
                case MagicType.mtThunder:
                case MagicType.mtLightingThunder:
                    Frame = MG_EXPLOSION;      // 原文 frame := -1，首次 Shift 时补成 ExplosionFrame
                    Fixed = true;
                    Repeat = false;
                    ExplosionFrame = MG_EXPLOSION;
                    break;
                case MagicType.mtFireThunder:
                    Frame = MG_EXPLOSION;
                    Fixed = true;
                    Repeat = false;
                    ExplosionFrame = MG_EXPLOSION;
                    // ImgLib := WMagic2（由调用方设置）
                    break;
                case MagicType.mtFlyAxe:
                    Frame = 3;
                    Fixed = false;
                    Repeat = true;
                    ExplosionFrame = 3;
                    break;
                case MagicType.mtFlyArrow:
                    Frame = 1;
                    Fixed = false;
                    Repeat = true;
                    ExplosionFrame = 1;
                    break;
                default:                        // mtFireWind / mtFireGun / mtKyulKai 在 NewMagic 里不建（或另行构造）
                    Frame = 0;
                    Fixed = false;
                    Repeat = false;
                    ExplosionFrame = 0;
                    break;
            }
            MagExplosionBase = EffectBase + EXPLOSIONBASE;
        }

        /// <summary>magiceff.pas@438-577 TMagicEff.Shift + @592-599 Run</summary>
        public bool Update(long nowMs)
        {
            // 施法动作还没播到 SpellFrame-1：这段时间只是挂着，不推进也不绘制
            if (nowMs < BornMs) return true;
            if (!Active) return false;
            if (nowMs - BornMs > 10000) return false;   // @596 10 秒硬超时

            // ---- 帧号推进（@455-471）：Repetition 循环，否则停在末帧并结束 ----
            if (Frame > 0 && nowMs - StepMs > NextFrameTime)
            {
                StepMs = nowMs;
                CurFrame++;
                int last = Start + Frame - 1;
                if (CurFrame > last)
                {
                    if (Repeat) CurFrame = Start;
                    else
                    {
                        CurFrame = last;
                        if (Fixed) { Active = false; return false; }
                    }
                }
            }

            // ---- 飞行 / 到点切爆炸（@472-576）----
            if (!Fixed)
            {
                float dur = FlyDurMs > 1f ? FlyDurMs : 1f;
                float t = (nowMs - FlyMs) / dur;
                if (t < 0f) t = 0f;
                if (t > 1f) t = 1f;
                FlyX = Fx + (Tx - Fx) * t;
                FlyY = Fy + (Ty - Fy) * t;

                // @518-533：crash 是三条件 —— ①贴到目标 15px 内 ②两个轴的距离都不再缩小
                // ③OverThrough：飞行方向突变 >= 2（绕过目标跑到另一侧）。第 ③ 条之前本地漏了。
                float rx = Tx - FlyX, ry = Ty - FlyY;
                int adx = (int)System.Math.Abs(rx), ady = (int)System.Math.Abs(ry);
                int passDir16 = GetFlyDirection16(FlyX, FlyY, Tx, Ty);
                bool crash = (adx <= 15 && ady <= 15)
                          || (adx >= PrevDisX && ady >= PrevDisY)
                          || OverThrough(OldDir16, passDir16);
                // @@528-532：原文只在「没 crash」时才更新 prevdisx/y，crash 那一帧不写
                if (!crash) { PrevDisX = adx; PrevDisY = ady; }
                OldDir16 = passDir16;

                // 台湾 magiceff.pas@549：`if crash and (TargetActor <> nil) then` 才切爆炸。
                // 之前本地在这里加过一条 `|| t >= 1f` 兜底（当时注释写「原文同缺陷，这里有意修正」），
                // 按「严格照原文」的铁律已回退：没有目标 actor 时，飞行特效一路飞到目标坐标后停在飞行帧，
                // 不切爆炸段——原版就是这样。
                if (crash && HasTargetActor)
                {
                    Fixed = true;
                    Start = 0;
                    CurFrame = 0;
                    Frame = ExplosionFrame;
                    Repeat = false;
                    StepMs = nowMs;
                    FlyX = Tx; FlyY = Ty;
                }
            }
            else
            {
                // 原文 FixedEffect 段的 DrawEff 仍画在 FlyX/FlyY，而 FlyX 此时等于目标屏幕坐标
                // （爆炸帧 MagExplosionBase 必须落在目标格，不能留在 0,0）
                FlyX = Tx; FlyY = Ty;
            }
            return Active;
        }

        /// <summary>与原文 TargetActor 非空等价（本地用目标 recog 是否解析到 actor 表示）</summary>
        public bool HasTargetActor;
        /// <summary>施法者 recog（TLightingThunder 前 6 帧画在施法者身上）</summary>
        public int OwnerRecog;
        /// <summary>目标 recog：FixedEffect 段的爆炸帧要跟目标 actor 的 Rx/Ry + Shift（magiceff.pas@569-575）</summary>
        public int TargetRecog;
        /// <summary>TNormalDrawEffect（NE_HEARTPALP）专用：帧基址 + curframe，普通绘制，播完即止</summary>
        public bool NormalDraw;

        /// <summary>ClFunc.pas@527-574 GetFlyDirection16：0=上 4=右 8=下 12=左，斜向按斜率阈值细分（1/2/3 等）</summary>
        public static int GetFlyDirection16(float sx, float sy, float ttx, float tty)
        {
            float fx = ttx - sx, fy = tty - sy;
            if (fx == 0f) return fy < 0f ? 0 : 8;
            if (fy == 0f) return fx < 0f ? 12 : 4;
            int r = 0;
            if (fx > 0f && fy < 0f)
            {
                r = 4;
                if (-fy > fx / 4f) r = 3;
                if (-fy > fx / 1.9f) r = 2;
                if (-fy > fx * 1.4f) r = 1;
                if (-fy > fx * 4f) r = 0;
            }
            if (fx > 0f && fy > 0f)
            {
                r = 4;
                if (fy > fx / 4f) r = 5;
                if (fy > fx / 1.9f) r = 6;
                if (fy > fx * 1.4f) r = 7;
                if (fy > fx * 4f) r = 8;
            }
            if (fx < 0f && fy > 0f)
            {
                r = 12;
                if (fy > -fx / 4f) r = 11;
                if (fy > -fx / 1.9f) r = 10;
                if (fy > -fx * 1.4f) r = 9;
                if (fy > -fx * 4f) r = 8;
            }
            if (fx < 0f && fy < 0f)
            {
                r = 12;
                if (-fy > -fx / 4f) r = 13;
                if (-fy > -fx / 1.9f) r = 14;
                if (-fy > -fx * 1.4f) r = 15;
                if (-fy > -fx * 4f) r = 0;
            }
            return r;
        }

        /// <summary>magiceff.pas@439-447 OverThrough：16 向突变 >= 2 且非 0/15 首尾环绕（绕到目标另一侧就算飞过头）</summary>
        private static bool OverThrough(int olddir, int newdir)
        {
            bool r = false;
            if (System.Math.Abs(olddir - newdir) >= 2)
            {
                r = true;
                if ((olddir == 0 && newdir == 15) || (olddir == 15 && newdir == 0)) r = false;
            }
            return r;
        }

        /// <summary>当前该画的帧号；返回 -1 表示这一帧不该画（对应原文 DrawEff 的 Active/距离判定）</summary>
        public int ResolveFrameIndex()
        {
            if (NormalDraw) return EffectBase + CurFrame;    // TNormalDrawEffect.DrawEff@1211 `img := EffectBase + curframe`
            switch (Type)
            {
                case MagicType.mtFlyAxe:            // TFlyingAxe.DrawEff@654-680
                    // `if Active and ((abs(FlyX-fireX) > ReadyFrame) or (abs(FlyY-fireY) > ReadyFrame))`
                    if (!(System.Math.Abs(FlyX - Fx) > ReadyFrame || System.Math.Abs(FlyY - Fy) > ReadyFrame)) return -1;
                    if (Fixed) return -1;           // 原文 Fixed 分支整段被 {…} 注释掉，不画
                    return FlyImageBase + Dir16 * 10 + CurFrame;

                case MagicType.mtFlyArrow:          // TFlyingArrow.DrawEff@696-726
                    // `if Active and ((abs(FlyX-fireX) > 40) or (abs(FlyY-fireY) > 40))`
                    if (!(System.Math.Abs(FlyX - Fx) > 40 || System.Math.Abs(FlyY - Fy) > 40)) return -1;
                    if (Fixed) return -1;           // 原文只画飞行段（爆炸段整段注释掉）
                    return FlyImageBase + Dir16 + CurFrame;

                case MagicType.mtFireBall:          // TFlyingFireBall.DrawEff@1250-1260
                    if (!(System.Math.Abs(FlyX - Fx) > ReadyFrame || System.Math.Abs(FlyY - Fy) > ReadyFrame)) return -1;
                    // tdir := GetFlyDirection(FlyX, FlyY, TargetX, TargetY) —— 8 向 × 10
                    return FlyImageBase + FireBallDir8 * 10 + CurFrame;

                case MagicType.mtThunder:
                case MagicType.mtFireThunder:       // TThuderEffect.DrawEff@963-971（img := EffectBase，不用 ExplosionFrame 偏移）
                    return EffectBase + CurFrame;

                case MagicType.mtLightingThunder:   // TLightingThunder.DrawEff@993
                    if (CurFrame >= 6) return -1;
                    return EffectBase + Dir16 * 10 + CurFrame;

                case MagicType.mtFireGun:           // TFireGunEffect 由 Node 单独画，这里不使用
                    return -1;

                case MagicType.mtExploBujauk:       // TExploBujaukEffect.DrawEff@1049-1075
                    if (!(System.Math.Abs(FlyX - Fx) > 30 || System.Math.Abs(FlyY - Fy) > 30 || Fixed)) return -1;
                    if (!Fixed) return EffectBase + Dir16 * 10 + CurFrame;    // 飞行：普通绘制
                    return MagExplosionBase + CurFrame;                       // 爆炸：加法

                case MagicType.mtBujaukGroundEffect: // TBujaukGroundEffect.DrawEff@1123-1161
                    if (!(System.Math.Abs(FlyX - Fx) > 30 || System.Math.Abs(FlyY - Fy) > 30 || Fixed)) return -1;
                    if (!Fixed) return EffectBase + Dir16 * 10 + CurFrame;
                    return EffectBase + (MagicNumber == 11 ? 16 : 18) * 10 + CurFrame;

                case MagicType.mtExplosion:         // TMagicEff.DrawEff@607
                    if (!(System.Math.Abs(FlyX - Fx) > 15 || System.Math.Abs(FlyY - Fy) > 15 || Fixed)) return -1;
                    return MagExplosionBase + CurFrame;

                case MagicType.mtGroundEffect:      // 同 TMagicEff.DrawEff，ImgLib=Mon21，MagExplosionBase=3580
                    return MagExplosionBase + CurFrame;

                default:                            // mtFly / mtReady
                    if (!(System.Math.Abs(FlyX - Fx) > 15 || System.Math.Abs(FlyY - Fy) > 15 || Fixed)) return -1;
                    if (!Fixed) return EffectBase + FLYBASE + Dir16 * 10 + CurFrame;   // @614
                    return MagExplosionBase + CurFrame;                                 // @624
            }
        }

        /// <summary>TFlyingFireBall 用的 8 向（由 Game1 在创建/更新时按 FlyX→TargetX 算好）</summary>
        public int FireBallDir8;

        /// <summary>该特效当前帧是否必须用加法混合绘制。
        /// TFlyingAxe / TFlyingArrow / TExploBujauk·TBujaukGroundEffect 的飞行段用普通 surface.Draw。</summary>
        public bool FrameNeedsAdditive()
        {
            if (NormalDraw) return false;      // TNormalDrawEffect 的 blending 由构造参数决定，NE_HEARTPALP 传 FALSE
            switch (Type)
            {
                case MagicType.mtFlyAxe:
                case MagicType.mtFlyArrow:
                    return false;
                case MagicType.mtExploBujauk:
                case MagicType.mtBujaukGroundEffect:
                    return Fixed;             // 只有爆炸段是 DrawBlend
                default:
                    return true;
            }
        }
    }
}
