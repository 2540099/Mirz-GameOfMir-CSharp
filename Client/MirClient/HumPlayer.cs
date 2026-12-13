using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MirClient;

/// <summary>
/// 玩家角色（对照台湾 Actor.pas THumActor + ClMain.pas ProcessActionMessages 的鼠标格步进移动）。
/// 素材 Hum.wil：10800 帧 = 18 套衣服 × 600（HUMANFRAME）；THumanAction 动作表：
///   ActStand (start=0,   frame=4, skip=4, ftime=200ms)
///   ActWalk  (start=64,  frame=6, skip=2, ftime=90ms)  每步 1 格（GetNextPosXY）
///   ActRun   (start=128, frame=6, skip=2, ftime=120ms) 每步 2 格（GetNextRunXY）
/// 帧号 = HUMANFRAME*Dress + start + Dir*(frame+skip) + 动作内帧
/// 步进插值（台湾 Shift(dir,step,cur,max)：位置 = 起点 + 方向*step*(cur/max)）
/// 输入：左键=走动（TargetX/Y），右键=近距转向/远距奔跑，Ctrl+左键=奔跑；
///       站立时面向鼠标方位（DirFromMouse 8 向）。
/// </summary>
public sealed class HumPlayer
{
    private const int HumanFrame = 600; // 台湾 HUMANFRAME（每套衣服帧数）

    // 台湾方向常量（ClFunc.pas DR_*）
    private const int DR_UP = 0, DR_UPRIGHT = 1, DR_RIGHT = 2, DR_DOWNRIGHT = 3,
                      DR_DOWN = 4, DR_DOWNLEFT = 5, DR_LEFT = 6, DR_UPLEFT = 7;

    public enum ActionKind { Stand = 0, Walk = 1, Run = 2, Attack = 3, Spell = 4, Struck = 5, Die = 6, Sitdown = 7, WarMode = 8, HeavyHit = 9, BigHit = 10, RushLeft = 11, RushRight = 12 }

    // 台湾 THumanAction 表（Actor.pas@74-89 HA 全文：start / frame / skip / ftime(ms)；方向步长 = frame+skip）
    private static readonly (int Start, int Frame, int Skip, int FTime)[] Actions =
    {
        (0, 4, 4, 200),   // ActStand
        (64, 6, 2, 90),   // ActWalk  —— 每步 1 格
        (128, 6, 2, 120), // ActRun   —— 每步 2 格
        (200, 6, 2, 85),  // ActHit
        (392, 6, 2, 60),  // ActSpell
        (472, 3, 5, 70),  // ActStruck
        (536, 4, 4, 120), // ActDie
        (456, 2, 0, 300), // ActSitdown
        (192, 1, 0, 200), // ActWarMode
        (264, 6, 2, 90),  // ActHeavyHit（SM_HEAVYHIT：start 264，与 ActHit 的 200 是两段不同的图）
        (328, 8, 0, 70),  // ActBigHit  （SM_BIGHIT：start 328 / frame 8 / skip 0）
        (128, 3, 5, 120), // ActRushLeft （SM_RUSH 奇数：start 128 / frame 3 / skip 5）
        (131, 3, 5, 120), // ActRushRight（SM_RUSH 偶数：start 131 = 128+3）
    };

    private readonly WilLibrary _hum;
    private readonly WilLibrary _weapon; // 武器层（台湾 WWeapon；null = 未加载）
    private readonly WilLibrary _hair;   // 头发层（台湾 WHairImg，Hair.wil 3600 帧 = 6 套 × 600）
    private readonly GraphicsDevice _device;

    public float GridX;   // 当前格坐标（步进插值中为小数）
    public float GridY;
    public int Dir;       // 0=上 1=右上 2=右 3=右下 4=下 5=左下 6=左 7=左上（台湾 cdir）
    public ActionKind Action = ActionKind.Stand;
    public int AnimFrame; // 动作内帧号（0..Frame-1）
    /// <summary>台湾 TActor.BoDigFragment（Actor.pas@486）：SM_HEAVYHIT 附 body 时置位，
    /// Run@2803-2815 在 frame=5 消费掉并建 TMapEffect 碎石。本人与远端同一套。</summary>
    public bool BoDigFragment;
    private double _animMs;
    public int Dress;     // 衣服（0 = 第一套）—— 台湾 DRESSfeature(Feature)
    public int WeaponIdx; // 武器外观编号（台湾 WEAPONfeature(Feature)；0/1 = 空手不画，>=2 画）
    /// <summary>台湾 TActor.HiterCode：打自己那一下的攻击者 recog（SM_STRUCK 的 wl.lTag1）。SetSound@1848 用它找 hiter 取武器音。</summary>
    public int HiterCode;
    /// <summary>台湾 TActor.MagicStruckSound：被魔法打中（&gt;=1 时普通受击音让位）。</summary>
    public int MagicStruckSound;
    /// <summary>台湾 THumActor.CurMagic.MagicSerial：本次施法的魔法序号，SetSound@1877-1881 用它算三段音（10000 + serial*10）。</summary>
    public int MagicSerial;
    public int Hair;      // 发型号（台湾 HAIRfeature(Feature)，0 = 光头）
    public int Sex;       // 性别（台湾 WORDER[Sex, ...]；0=男 1=女）
    public int ChrLight;  // 角色自身光源等级 0..5（台湾 Actor.pas @524 ChrLight；服务器
                          // SM_CHARINFO 由 cdir 高字节赋值 PlayScn.pas @1979/@2012，
                          // ClMain.pas @4240 SM_LIGHTINGCHANGE 由 msg.Param 赋值；默认 0）
    public int MagLight;  // 施法时的魔法光（台湾 THumActor.Light @2988-2997：BoUseMagic 时
                          // 取 max(ChrLight, MagLight)；MagLight 由魔法特效设 2..4，Actor.pas @2652-2739）

    // ---- 本人施法本体魔法帧（台湾 Actor.pas@490 / @503-505 + @3064-3076）----
    // 台湾本人和其他人形角色走**同一个** THumActor.DrawChr，其中 @3064-3076 会把施法魔法图案
    // 叠在角色身上，条件只有 BoUseMagic 且 CurMagic.EffectNumber > 0，没有任何 Myself 排除。
    // 本地远端 actor 早就有这四个字段（Actors.cs@220-229），本人侧一个都没有 ——
    // 于是别人看得见你施法时身上的魔法图案，你自己看不见。
    /// <summary>台湾 Actor.pas@490 BoUseMagic：正在施法。@2705 唯一置 TRUE（SM_SPELL），
    /// @2123/@2128（他人）/ @2929/@2933（本人放行后）清 FALSE，@2519 CalcActorFrame 每次重算也清。</summary>
    public bool BoUseMagic;
    /// <summary>台湾 Actor.pas@503 CurEffFrame：施法特效当前帧，每 tick 恒 +1（@2099/@2104、@2912/@2917）。</summary>
    public int CurEffFrame;
    /// <summary>台湾 Actor.pas@504 SpellFrame（默认 DEFSPELLFRAME=10，@25）。@2706-2723 按
    /// CurMagic.EffectNumber 分支：22 → 10、26 → 20、35 → 15、其余 10。</summary>
    public int SpellFrame = 10;
    /// <summary>台湾 CurMagic.EffectNumber（本地远端叫 SpellEffectNumber）：本次施法消息的 Series，
    /// 既是 @2706-2723 的分支依据，也是 @3067 GetEffectBase 的索引来源。</summary>
    public int SpellEffectNumber;
    /// <summary>@2714：EffectNumber = 26 时 `frametime := frametime div 2`（60 → 30ms）。
    /// 0 表示不覆盖，用 HA.ActSpell.ftime(60)。</summary>
    public double SpellFTimeOverride;
    /// <summary>台湾 FrmMain.WMagic2（magiceff.pas@270-295 GetEffectBase 的 mtype=0 例外表：
    /// mag in [33,34,35,8,27] 取 Magic2）。由 Game1 注入（_magic2）。</summary>
    public WilLibrary Magic2;

    /// <summary>台湾 Actor.pas@491-493 `BoHitEffect / HitEffectNumber` —— 物理攻击打击光效
    /// （SM_POWERHIT=1 / LONGHIT=2 / WIDEHIT=3 / FIREHIT=4 / CROSSHIT=6），HitEffectTick 是设置时刻，
    /// 用来近似原文 Run@2935「动作播完 BoHitEffect := FALSE」。</summary>
    public bool BoHitEffect;
    public int HitEffectNumber;
    public int HitEffectTick;

    /// <summary>台湾 Actor.pas@477 `State: LongInt` —— 服务端下发的状态位（STATE_OPENHEATH=$00000002 等）。</summary>
    public int Status;

    /// <summary>
    /// 台湾 Actor.pas@510 `GenAniCount` / `CurBubbleStruck` + `genanicounttime`：
    /// `THumActor.Run@2860-2865` 每 120ms 各 +1（受击帧另判 `CurBubbleStruck &lt; 3`，@3049）。
    /// 护体气泡（魔法盾）帧号 = `MAGBUBBLEBASE + (GenAniCount mod 3)`，本人与远端同一套。
    /// </summary>
    public int GenAniCount;
    public int CurBubbleStruck;
    public long GenAniCountTime;

    /// <summary>
    /// 台湾 Actor.pas@1076-1091 ReadyAction 的头一段：SM_TURN/WALK/BACKSTEP/RUSH/RUSHKUNG/RUN/DIGUP/ALIVE
    /// 一律先 `Feature := msg.feature; State := msg.state`，随后
    /// `if State and STATE_OPENHEATH <> 0 then BoOpenHealth := TRUE`
    /// else 分支（2003/03/04 补丁）是「自己不在别人的 ViewList 里才关血条」，对本人视角等价关闭。
    /// </summary>
    public void ApplyState(int state)
    {
        Status = state;
        if ((state & 0x00000002) != 0) BoOpenHealth = true;
        else BoOpenHealth = false;
    }

    // ---- 头顶三样：血条 / 名字 / 说话（台湾 Actor.pas @470-511 + DrawScrn.pas @285-353）----
    public bool BoOpenHealth;          // @511 BoOpenHealth: Boolean —— 血条总开关
    public bool BoInstanceOpenHealth;  // @290 临时血条，OpenHealthTime 到期自动关
    public uint OpenHealthStart;       // 临时血条起始时刻
    public uint OpenHealthTime;        // 临时血条持续时长（ms）
    public string SayText = "";        // actor.Saying[0]（空 = 不说话）
    public string[] SayLines = new string[11]; // actor.Saying[0..SayLineCount-1]，按 '\' 切分最多 11 行
    public int SayLineCount;           // actor.SayLineCount
    public int[] SayWidths = new int[11];      // actor.SayWidths[]：每行 TextWidth，用于水平居中
    public uint SayTime;               // @2373 SayTime := GetTickCount（4 秒后消失）
    public int SayX, SayY;             // @1098-1101 每帧算出的说话/名字/血条屏幕锚点
    public int DownDrawLevel;          // @1100 DownDrawLevel（本地恒 0）
    public int LastFramePy;            // 最近一帧 sprite 的 Py（说话/血条定位用）

    // ---- 台湾三条 Offset（Actor.pas @1480-1487 / @2526-2534 两处同构）----
    public int Feature;                 // 台湾 TActor.Feature: integer（@453），整包 32 位
    public int BodyOffset;              // = HUMANFRAME * Dress
    public int HairOffset = -1;         // = HUMANFRAME * (hair + Sex)，-1 = 不画
    public int WeaponOffset;            // = HUMANFRAME * weapon

    // ---- 格步进移动状态（对照台湾 TargetX/TargetY + ProcessActionMessages）----
    public int TargetX = -1;  // 目标格（-1 = 无目标）
    public int TargetY = -1;
    private int _fromX, _fromY;  // 当前步起点格
    private int _toX, _toY;      // 当前步终点格
    private bool _runStep;       // 当前步是否奔跑（movestep=2）
    private int _stepDir;        // 当前步方向
    private int _stepProgress;   // 当前步已推进帧数（0..Frame，>=Frame 完成一步）
    private bool _stepActive;    // 服务器回包驱动的单步动画（无本地 TargetX）
    // ---- 冲撞/突进类动作的位移插值（台湾 Actor.pas@2250-2252 Move 每帧 Shift 一次）----
    private float _rushFromX = -1, _rushFromY = -1, _rushToX = -1, _rushToY = -1;
    public bool IsMoving => TargetX >= 0;
    /// <summary>台湾 TActor.IsIdle（Actor.pas）：只看「当前有没有动作在播」，与有没有目标格无关。
    /// 若把 IsMoving 也算进来，设了目标后 CanNextAction 恒 false，ProcessActionMessages 会连一步都发不出去。</summary>
    public bool CanNextAction => !(_stepProgress > 0 || _stepActive || _actingOnce || _dead || _lockEndFrame)
                                 // 台湾 ClMain.pas@3552 `Myself.State and $04000000 = 0`：
                                 // 带这一位（灰化）时连动作都不许发。本地原先漏了这一条（G2）
                                 && (Status & 0x04000000) == 0
                                 // 台湾 ClMain.pas@3553：冲撞后 300ms / 后退后 1 秒不可行动
                                 && Environment.TickCount64 - _dizzyStart > _dizzyTime;
    public bool MovingRun => _runStep;

    // ---- 一次性动作（攻击/施法/受伤/死亡/坐下/战斗姿态）：播完回站立，Die 保持最后一帧 ----
    private bool _actingOnce;
    private ActionKind _onceKind;
    // 台湾 TActor.WarMode：攻击/重击/大击/施法后置 TRUE，保持 4 秒（Actor.pas@1697-1701），
    // 期间静止帧是 ActWarMode(192+Dir) 的战斗姿态，不是 ActStand 的呼吸动画。
    private bool _warMode;
    private int _warModeTime;
    private bool _dead;
    // 台湾 Actor.pas@531 LockEndFrame（默认值 @873 := FALSE）+ PlayScn.pas@770-792：
    // 主循环每 100ms 产生一次 movetick，走完一步时置 LockEndFrame 冻结末帧，
    // 直到下一次 movetick（@788）才解锁，解锁后才 ProcMsg 发下一步 —— 每步 6 帧 × 100ms，
    // 再加 0~100ms 的锁余量。@789 `if not actor.LockEndFrame` 期间该 actor 连 Run 都不跑。
    private bool _lockEndFrame;
    private long _lockEndFrameUntil;   // 解锁时刻（Environment.TickCount64，ms）

    // ---- 台湾 ClMain.pas@476-477 DizzyDelayStart / DizzyDelayTime + CanNextAction@3549-3557 ----
    // 原文判定：`if (Myself.IsIdle) and (Myself.State and $04000000 = 0) and
    //            (GetTickCount - DizzyDelayStart > DizzyDelayTime) then Result := TRUE`
    // 赋值点只有两处、只对本人：
    //   Actor.pas@2268-2273  CurrentAction = SM_RUSH → 300ms（Move 每 tick 刷新，等价「冲撞播完后 300ms」）
    //   Actor.pas@2308-2311  SM_BACKSTEP 走到 startframe → 1000ms（后退播完后 1 秒）
    private long _dizzyStart;
    private int _dizzyTime;
    /// <summary>本条 Walk 是 SM_BACKSTEP 的后退动作（台湾 Actor.pas@2288 分支），
    /// 播完要置 1000ms 眩晕；普通走路不置。</summary>
    public bool BoBackStep;
    /// <summary>
    /// 台湾 TActor.Abil.Level。只由 SM_ABILITY(@8633 登录链) 更新，客户端拿不到别人的等级，
    /// 所以远端 actor 的 Level 恒为 0 —— 那正是 Actor.pas@1157-1159 给他人算出 200 的原因。
    /// </summary>
    public int Level;

    // ---- G 组补齐用的外部注入与状态 ----
    /// <summary>
    /// 台湾 ClMain.pas@3536-3547 ServerAcceptNextAction：
    /// Result := TRUE; if ActionLock then Result := FALSE（10 秒兜底解锁）。
    /// THumActor.Run@2925-2934 里本人动作播到 endframe 后不立刻清零，
    /// 要它放行才 CurrentAction := 0; BoUseMagic := FALSE（他人侧无条件清零）。
    /// 由 Game1 注入（Game1.ServerAcceptNextAction 就是 @3536 的 1:1 实现）。
    /// </summary>
    public Func<bool> ServerAccept;

    /// <summary>
    /// 同一格是否被其他角色占住（台湾 PlayScn.pas@1644-1657 TPlayScene.CrashMan：
    /// a.Visible and a.BoHoldPlace and not a.Death 且同格）。由 Game1 注入（Game1.CrashMan）。
    /// 本地走路侧已在 Game1.CanWalkCell 判了，但 HumPlayer 内部（含跑步 CanRun）只看地图格，
    /// 于是跑 2 格能穿过站在中间格的角色（G5）。
    /// </summary>
    public Func<int, int, bool> CellBlocked;

    /// <summary>
    /// 台湾 FrmMain.WMagic：武器破损光效帧取自它
    /// （Actor.pas@3112 idx := WPEFFECTBASE + Dir*10 + CurWpEffect）。由 Game1 注入（_magic）。
    /// </summary>
    public WilLibrary Magic;

    /// <summary>
    /// 台湾 Actor.pas@577 smoothmovetime（在移动结束处 @2259/@2264/@2307/@2316 赋值）：
    /// THumActor.Run@2969-2979 的静止分支外层还有 if GetTickCount - smoothmovetime > 200
    /// —— 刚停步的头 200ms 不推站立帧（G6）。
    /// </summary>
    private long _smoothMoveTime;

    /// <summary>
    /// 台湾 Actor.pas@29-30 MAXWPEFFECTFRAME=5 / WPEFFECTBASE=3750 + @2839-2843 DoWeaponBreakEffect：
    /// 武器破损时 BoWeaponEffect := TRUE; CurWpEffect := 0；@2866-2873 每 120ms Inc(CurWpEffect)，
    /// 到 5 时 BoWeaponEffect := FALSE（所以实际播 0..4 五帧）。
    /// </summary>
    public bool BoWeaponEffect;
    public int CurWpEffect;
    private long _wpEffectTime;
    private const int MaxWpEffectFrame = 5;      // @29
    private const int WpEffectBase = 3750;       // @30

    /// <summary>
    /// 台湾 TActor.MsgList（Actor.pas@917 MsgList.Add / @1204-1265 TActor.ProcMsg）：
    /// 一次性动作消息不是「来了一条就必须马上播」，而是入队；@1211 `if CurrentAction <> 0 then break`
    /// 表示当前动作没播完时消息留在队列里，等动作结束（CurrentAction 归 0）才 ReadyAction 取队首播放。
    /// 本地原先在 PlayOnce 里直接 return false 丢弃，所以走路、连击中挨打永远看不到受击动作。
    /// </summary>
    private readonly List<ActionKind> _pendingOnce = new List<ActionKind>(8);
    public bool IsActingOnce => _actingOnce;
    public bool IsDead => _dead;

    /// <summary>播放一次性动作（台湾 ProcessActionMessages：当前动作未播完不接受新动作）。
    /// 移动中 / 已死 / 正在播其他一次性动作 → 拒绝</summary>
    public bool PlayOnce(ActionKind kind)
    {
        if (_dead) return false;
        if (kind != ActionKind.Walk) BoBackStep = false;   // 后退标记只对紧跟的那条后退 Walk 生效
        // 台湾 Actor.pas@920-951 TActor.UpdateMsg：队列里同类 ident 先删掉（@931-934 是自己 / @941-949 是别人），
        // 再 @938 SendMsg 追加到队尾；@1211 ProcMsg 在 CurrentAction <> 0 时把消息留在队列里，动作结束才播。
        if (_actingOnce || IsMoving || _stepProgress > 0)
        {
            EnqueueOnce(kind);
            return false;
        }
        // 台湾 THumActor.CalcActorFrame@2756-2757（SM_STRUCK 分支）：
        //   genanicounttime := GetTickCount; CurBubbleStruck := 0
        // @3049 用 CurBubbleStruck < 3 选受击护体帧（3900..3902），不归零就永远进不了这个分支（G3）
        if (kind == ActionKind.Struck)
        {
            CurBubbleStruck = 0;
            GenAniCountTime = Environment.TickCount64;
        }
        _actingOnce = true;
        _onceKind = kind;
        Action = kind;
        AnimFrame = 0;
        _animMs = 0;
        // 台湾 THumActor.CalcActorFrame@2519 每次重算帧段都无条件清这两个标记 ——
        // 也就是「换了新动作 = 上一次施法/打击的光效不算数了」。本地没有 CalcActorFrame，
        // 换动作的统一入口就是 PlayOnce，在这里对齐。
        BoUseMagic = false;
        BoHitEffect = false;        // @2520 与 @2519 成对：两个标记都清，缺一个就会残留上一次的攻击光效
        // 台湾 CalcActorFrame@2704-2705（SM_SPELL 分支）：CurEffFrame := 0; BoUseMagic := TRUE。
        // 这两句必须在「动作真正起步」时落地 —— 消息在队列里排队等前一个动作播完时不能提前置位，
        // 否则 @3064 那块会拿着上一次的 CurEffFrame 往身上画图案。本地入队由本方法上方的
        // EnqueueOnce 处理，能走到这里就是已经在播。
        if (kind == ActionKind.Spell)
        {
            CurEffFrame = 0;
            BoUseMagic = true;
        }
        // 台湾 Actor.pas@2648/@2684/@2694/@2726：这几类动作都同时置 WarMode（保持 4 秒）
        if (kind == ActionKind.Attack || kind == ActionKind.HeavyHit
            || kind == ActionKind.BigHit || kind == ActionKind.Spell)
        {
            _warMode = true;
            _warModeTime = Environment.TickCount;
        }
        return true;
    }

    /// <summary>发起攻击（台湾 caAttack → CurrentAction:=TA_HIT）</summary>
    /// <summary>台湾 Actor.pas@920-951 TActor.UpdateMsg：同类先删再追加到队尾。</summary>
    private void EnqueueOnce(ActionKind kind)
    {
        for (int i = 0; i < _pendingOnce.Count; i++)
            if (_pendingOnce[i] == kind) { _pendingOnce.RemoveAt(i); break; }
        if (_pendingOnce.Count >= 8) _pendingOnce.RemoveAt(0);
        _pendingOnce.Add(kind);
    }

    /// <summary>台湾 Actor.pas@1204-1265 TActor.ProcMsg：`if CurrentAction <> 0 then break`，
    /// 只有当前动作为空才取队首交给 ReadyAction（@1185 CurrentAction := msg.Ident）。</summary>
    private void PumpPending()
    {
        if (_dead) { _pendingOnce.Clear(); return; }
        if (_actingOnce || IsMoving || _stepProgress > 0 || _pendingOnce.Count == 0) return;
        ActionKind k = _pendingOnce[0];
        _pendingOnce.RemoveAt(0);
        PlayOnce(k);
    }

    public bool StartAttack() => PlayOnce(ActionKind.Attack);

    /// <summary>
    /// 台湾 Actor.pas@2839-2843 DoWeaponBreakEffect：BoWeaponEffect := TRUE; CurWpEffect := 0。
    /// 本地由 SM_BREAKWEAPON（Game1.GameMsg.cs）在自己武器被打断时调用。
    /// _wpEffectTime 一并置为当前时刻：原文该字段留着上次的值，若不重置会让第一次
    /// 120ms 判定立刻成立、直接跳过第 0 帧。
    /// </summary>
    public void StartWeaponBreakEffect()
    {
        BoWeaponEffect = true;
        CurWpEffect = 0;
        _wpEffectTime = Environment.TickCount64;
    }

    /// <summary>台湾 Actor.pas@2562-2585 SM_RUSH（野蛮冲撞）：强制接管当前动作，
    /// 每次在 ActRushLeft(128) / ActRushRight(131) 之间翻转，各 3 帧 / skip 5 / ftime 120。
    /// 与 PlayOnce 不同，这里不因「正在走」而拒绝 —— 台湾 ReadyAction@1185 是直接改写 CurrentAction。</summary>
    public bool PlayRush(bool left, float fromX = -1, float fromY = -1, float toX = -1, float toY = -1)
    {
        if (_dead) return false;
        CancelMove();                        // 停掉本地步进，否则走路帧会盖住冲撞帧
        _stepActive = false; _stepProgress = 0;   // 冲撞自己算插值，不交给步进分支
        // 台湾 Move()@2250-2252：这一格的位移是在 3 帧里 Shift 平滑滑过去的，
        // 不是落格瞬移（原来 PlaceSelf 直接落格，观感就是「人先跳过去再冲」）。
        if (fromX >= 0) { GridX = fromX; GridY = fromY; }
        _rushFromX = fromX >= 0 ? fromX : GridX;
        _rushFromY = fromY >= 0 ? fromY : GridY;
        _rushToX = toX;
        _rushToY = toY;
        BoUseMagic = false;     // @2519 成对：冲撞换帧段同样中断施法
        BoHitEffect = false;    // @2520 成对：清上一次的打击光效
        _actingOnce = true;
        _onceKind = left ? ActionKind.RushLeft : ActionKind.RushRight;
        Action = _onceKind;
        AnimFrame = 0;
        _animMs = 0;
        return true;
    }

    /// <summary>台湾 SM_RUSHKUNG（Actor.pas@2586-2596）用 HA.ActRun 完整 6 帧，强制接管当前动作。</summary>
    public bool PlayRushKung(float fromX = -1, float fromY = -1, float toX = -1, float toY = -1)
    {
        if (_dead) return false;
        CancelMove();
        _stepActive = false; _stepProgress = 0;
        if (fromX >= 0) { GridX = fromX; GridY = fromY; }
        _rushFromX = fromX >= 0 ? fromX : GridX;
        _rushFromY = fromY >= 0 ? fromY : GridY;
        _rushToX = toX;
        _rushToY = toY;
        BoUseMagic = false;     // @2519 成对：连招冲撞同样中断施法
        BoHitEffect = false;    // @2520 成对：清上一次的打击光效
        _actingOnce = true;
        _onceKind = ActionKind.Run;
        Action = _onceKind;
        AnimFrame = 0;
        _animMs = 0;
        return true;
    }

    /// <summary>台湾 SM_SITDOWN / SM_BUTCH → CurrentAction := TA_SITDOWN</summary>
    public bool Sitdown() => PlayOnce(ActionKind.Sitdown);

    /// <summary>台湾 PlayScene.SendMsg(SM_MAGICFIRE_FAIL) → 撤销正在播的攻击/施法一次性动作</summary>
    public void CancelAttack()
    {
        if (_actingOnce && (_onceKind == ActionKind.Attack || _onceKind == ActionKind.Spell
                            || _onceKind == ActionKind.HeavyHit || _onceKind == ActionKind.BigHit))
        {
            _actingOnce = false;
            Action = ActionKind.Stand;
            AnimFrame = 0;
            _animMs = 0;
            // 台湾 TActor.Run@2120-2128：撤销施法同样要清 BoUseMagic（走的是同一个「动作结束」分支），
            // 否则 @3064 那块会继续按残留的 CurEffFrame 往身上画魔法图案。
            BoUseMagic = false;
            BoHitEffect = false;    // @2935：动作结束一并清打击光效（撤销同样是结束）
        }
    }

    /// <summary>
    /// 台湾 Actor.pas@1036-1050 的两种死亡：
    ///   SM_DEATH    → startframe := endframe，直接定格 ActDie 最后一帧（尸体姿势，不播过程）
    ///   SM_NOWDEATH → 从 ActDie.start 播满 frame 帧后保持最后一帧
    /// ActDie 表 (536,4,4,120)：末帧 AnimFrame=3 才是倒地；停在 0 会呈现站姿。
    /// </summary>
    public void Die(bool freezeFrame = true)
    {
        _dead = true;
        _pendingOnce.Clear();   // 死后 PlayOnce 一律拒绝，队列残留会在复活时突然补播
        BoUseMagic = false;     // 台湾 CalcActorFrame@2519：死亡换帧段同样清施法标记
        BoHitEffect = false;    // @2520 成对
        SpellFTimeOverride = 0;
        Action = ActionKind.Die;
        _animMs = 0;
        if (freezeFrame)
        {
            _actingOnce = false;
            AnimFrame = Math.Max(0, Actions[(int)ActionKind.Die].Frame - 1);
        }
        else
        {
            _actingOnce = true;
            _onceKind = ActionKind.Die;
            AnimFrame = 0;
        }
    }

    /// <summary>复活（台湾 SM_ALIVE → 站立）</summary>
    public void Revive()
    {
        _dead = false;
        _actingOnce = false;
        Action = ActionKind.Stand;
        AnimFrame = 0;
        _animMs = 0;
    }

    public HumPlayer(WilLibrary hum, WilLibrary weapon, GraphicsDevice device, float gx, float gy)
        : this(hum, weapon, null, device, gx, gy)
    {
    }

    public HumPlayer(WilLibrary hum, WilLibrary weapon, WilLibrary hair, GraphicsDevice device, float gx, float gy)
    {
        _hum = hum;
        _weapon = weapon;
        _hair = hair;
        _device = device;
        GridX = gx;
        GridY = gy;
        WeaponOffset = HumanFrame * WeaponIdx;
        BodyOffset = HumanFrame * Dress;
    }

    /// <summary>
    /// 台湾 <c>Actor.pas @1470-1496 FeatureChanged</c> 与 <c>@2515-2535 CalcActorFrame</c>（两处同构，逐句照抄）：
    /// <code>
    /// 1477/2523  hair   := HAIRfeature (Feature);
    /// 1478/2524  dress  := DRESSfeature (Feature);
    /// 1479/2525  weapon := WEAPONfeature (Feature);
    /// 1480/2526  BodyOffset := HUMANFRAME * (dress);
    /// 1481/2528  haircount := WHairImg.ImageCount div HUMANFRAME div 2;
    /// 1482/2529  if hair > haircount-1 then hair := haircount-1;
    /// 1483/2530  hair := hair * 2;
    /// 1484/2531  if hair > 1 then HairOffset := HUMANFRAME * (hair + Sex) else HairOffset := -1;
    /// 1487/2534  WeaponOffset := HUMANFRAME * weapon;
    /// </code>
    /// `Race = 0`（human）才走这条；其他种族走 `APPRfeature` + `GetOffset`（本地未接怪物层，直接跳过）。
    /// </summary>
    public void ApplyFeature(int feature)
    {
        Feature = feature;
        if (FeatureBits.Race(feature) != 0) return;

        Hair = FeatureBits.Hair(feature);
        Dress = FeatureBits.Dress(feature);
        WeaponIdx = FeatureBits.Weapon(feature);
        Sex = Dress & 1;                                      // PlayScn.pas @1813-1816  Sex := dress mod 2

        BodyOffset = HumanFrame * Dress;

        int haircount = _hair != null ? _hair.ImageCount / HumanFrame / 2 : 0;
        if (haircount < 1)
        {
            HairOffset = -1;                 // 没有 Hair.wil → 不画头发
        }
        else
        {
            if (Hair > haircount - 1) Hair = haircount - 1;   // @1482 / @2529
            Hair *= 2;                                        // @1483 / @2530
            HairOffset = Hair > 1 ? HumanFrame * (Hair + Sex) : -1;  // @1484-1486 / @2531-2533
        }
        WeaponOffset = HumanFrame * WeaponIdx;                // @1487 / @2534
    }

    /// <summary>设置移动目标（左键=walk，Ctrl+左键/右键远距=run）。目标为当前格时视为点自己，不移动
    /// 台湾语义：MouseDown/MouseMove 只更新 TargetX/Y，步由 ProcessActionMessages 每帧发起、当前步不被打断。
    /// 故：目标未变或正在走时不得重起步（否则动画卡第 0 帧）；静止时立即发起第一步。</summary>
    public void SetTarget(int tx, int ty, bool run)
    {
        tx = Math.Clamp(tx, 0, 65535);
        ty = Math.Clamp(ty, 0, 65535);
        int cx = (int)MathF.Round(GridX), cy = (int)MathF.Round(GridY);
        if (tx == cx && ty == cy)
        {
            CancelMove(); // 点自己：不移动（台湾为捡物，本地暂不实现）
            return;
        }
        bool walking = IsMoving || _stepProgress > 0;
        if (walking && tx == TargetX && ty == TargetY) return; // 目标未变：不重起步（拖动同格微动防重置）
        TargetX = tx;
        TargetY = ty;
        _runStep = run;
        if (!walking)
            TryNextStep(); // 静止时立即发起第一步；移动中仅更新目标，当前步走完后自动向新目标走
    }

    /// <summary>
    /// 动作帧时长（ms）。受伤动作不用表值，用台湾动态 struckframetime：
    /// Actor.pas@1157-1159 ProcMsg 收到 SM_STRUCK 时
    ///   `n := Round(200 - Abil.Level*5); if n > 80 then struckframetime := n else struckframetime := 80`
    /// @1032（TActor.CalcActorFrame）/ @2752（THumActor.CalcActorFrame）都是
    ///   `frametime := struckframetime; // pm.ActStruck.ftime` —— 表里的 ftime 被注释掉了，不参与。
    /// 等级越高受伤动作越快；Lv≥24 触底 80ms。
    /// </summary>
    private double ActionFTime(ActionKind k)
    {
        if (k == ActionKind.Struck) return Math.Max(80.0, 200.0 - Level * 5.0);
        // 台湾 Actor.pas@2702 + @2714：施法先取 HA.ActSpell.ftime(60)，EffectNumber = 26 时再 div 2（30ms）。
        if (k == ActionKind.Spell && SpellFTimeOverride > 0) return SpellFTimeOverride;
        return Actions[(int)k].FTime;
    }

    /// <summary>
    /// 服务器 SM_WALK / SM_RUN 驱动的一步动画（台湾 TActor ReadyAction：CurrentAction := SM_WALK，
    /// 从旧格走到回包给的新格；客户端自己不再决定目标）。
    /// </summary>
    public void StepFrom(int fromX, int fromY, int toX, int toY, int dir, bool run)
    {
        if (_dead) return;
        BoBackStep = false;   // 服务端驱动的正常走动，不再是后退动作
        _fromX = fromX; _fromY = fromY;
        _toX = toX; _toY = toY;
        _runStep = run;
        _stepDir = dir & 0xFF;
        Dir = dir & 0xFF;
        _stepProgress = 0;
        // 台湾 PlayScn.pas@771-776：movetick 是全局 100ms 节拍（`if GetTickCount - MoveTime >= 100`），
        // Move（推进一帧）只在这个节拍上被调用，ReadyAction 只是摆好起始位置。
        // 所以第一帧位移发生在「下一个 100ms 节拍」，不是起步瞬间、也不是起步后满 100ms。
        // 本地原来从 0 累加 _animMs，等于每步凭空多等满 100ms 才出第一帧 —— 那 100ms 完全静止，就是「一步一顿」。
        // 这里把初值设成「距下一个 100ms 网格的余量」，让首帧恰好落在节拍上。
        _animMs = 100.0 - (Environment.TickCount64 % 100);
        _stepActive = true;
        _actingOnce = false;
        Action = run ? ActionKind.Run : ActionKind.Walk;
        AnimFrame = 0;
        TargetX = -1; TargetY = -1;   // 目标不再由本地决定（分段目标只来自输入层发包决策）
    }

    /// <summary>取消后续移动目标（台湾 MouseUp: TargetX:=-1 —— 只清目标，当前步自然走完再站立）</summary>
    public void CancelMove()
    {
        TargetX = -1;
        TargetY = -1;
        // 当前步继续走完：不在步中途重置进度/动作（落格处由 Update 转站立）
    }

    /// <summary>原地转向目标格（台湾右键近距 CM_TURN：方向 = GetNextDirection）</summary>
    public void TurnTo(int tx, int ty)
    {
        CancelMove();
        Dir = GetNextDirection((int)MathF.Round(GridX), (int)MathF.Round(GridY), tx, ty);
    }

    /// <summary>更新：鼠标控制方向/走动/奔跑 + 动画帧推进</summary>
    public void Update(GameTime gt, MapFile map, MouseState ms, int screenW, int screenH)
    {
        // 台湾 Actor.pas@2860-2865（THumActor.Run 最开头、在「移动类动作直接 exit」@2875 之前）：
        //   每 120ms 递增一次护体动画计数，走动/跑动/冲撞期间照样推进。
        //   护体气泡帧 = MAGBUBBLEBASE + (GenAniCount mod 3)；受击时改 MAGBUBBLESTRUCKBASE + CurBubbleStruck（@3049-3052）。
        //   远端侧在 BodyFrameOf@5876 已有这一段，本人侧此前完全没有，于是本人看不到自己的魔法盾。
        if (Environment.TickCount64 - GenAniCountTime > 120)
        {
            GenAniCountTime = Environment.TickCount64;
            GenAniCount++;
            if (GenAniCount > 100000) GenAniCount = 0;
            CurBubbleStruck++;
        }

        // 台湾 THumActor.Run@2866-2873（紧接上面护体计数、同样在「移动类直接 exit」@2875 之前）：
        //   if BoWeaponEffect and (GetTickCount - wpeffecttime > 120) then begin wpeffecttime := GetTickCount;
        //      Inc(CurWpEffect); if CurWpEffect >= MAXWPEFFECTFRAME then BoWeaponEffect := FALSE end
        if (BoWeaponEffect && Environment.TickCount64 - _wpEffectTime > 120)
        {
            _wpEffectTime = Environment.TickCount64;
            CurWpEffect++;
            if (CurWpEffect >= MaxWpEffectFrame) BoWeaponEffect = false;
        }

        // 一次性动作（攻击 6 帧/受伤 3 帧/死亡 4 帧…）：按 HA 表推进，播完回站立；Die 停最后一帧
        if (_actingOnce)
        {
            var ah = Actions[(int)Action];
            double ft = ActionFTime(Action);   // 受伤用动态 struckframetime（台湾 @1032 / @2752）
            _animMs += gt.ElapsedGameTime.TotalMilliseconds;
            while (_animMs >= ft)
            {
                _animMs -= ft;
                // 台湾 THumActor.Run@2908-2918（本人段；远端 @2095-2110 同构）：
                //   if BoUseMagic then begin
                //      if (CurEffFrame = SpellFrame-2) or (MagicTimeOut) then begin
                //         ... Inc(currentframe); Inc(CurEffFrame); starttime := GetTickCount;
                //      end else begin
                //         if currentframe < endframe - 1 then Inc(currentframe);
                //         Inc(CurEffFrame); starttime := GetTickCount;
                //      end;
                //   end else begin Inc(currentframe); starttime := GetTickCount; end;
                // 也就是说：施法期间动作帧被 CurEffFrame 卡住 —— 前 SpellFrame-2 个 tick 只推到
                // 「倒数第二帧」（endframe-1），第 SpellFrame-2 个 tick 才推末帧，之后帧号停住，
                // 等 CurEffFrame 走到 SpellFrame-1（@2937-2963 建特效那一瞬）整个动作才收尾。
                // ActSpell 只有 6 帧而 SpellFrame 默认 10，所以施法动作明显比挥刀「拖」得久。
                // 本地本人侧原来把施法当普通一次性动作匀速推完（6×60ms=360ms），
                // 既没有这层门控，也没有本体魔法帧进度，观感与台湾不同。
                if (_onceKind == ActionKind.Spell && BoUseMagic)
                {
                    if (AnimFrame < ah.Frame - 1)
                    {
                        // 台湾把 `Inc(CurEffFrame)` 写在 `if currentframe < endframe` 分支内 ——
                        // 帧还没到 endframe 才推进计数器。本地 AnimFrame 就是 currentframe-startframe。
                        int cap = (CurEffFrame == SpellFrame - 2) ? ah.Frame - 1 : ah.Frame - 2;
                        if (AnimFrame < cap) AnimFrame++;
                        CurEffFrame++;
                    }
                    else if (CurEffFrame < SpellFrame - 1)
                    {
                        // 帧已到 endframe，只剩最后一步：等 CurEffFrame 追上 SpellFrame-1。
                        // 台湾第 SpellFrame-1 个 tick 正好落在「currentframe = endframe」那个 tick 上，
                        // 那一刻 @2937-2963 才 NewMagic 建特效；此前 BoUseMagic 必须还是 TRUE。
                        CurEffFrame++;
                    }
                    continue;
                }
                AnimFrame++;
            }
            // 台湾 THumActor.Run@2925-2937：施法动作的「播完」不是帧号到 endframe，而是
            // CurEffFrame 追上 SpellFrame-1 之后；本地按这个条件放行收尾。
            bool spellTail = _onceKind == ActionKind.Spell && BoUseMagic
                             && CurEffFrame >= SpellFrame - 1;
            if (AnimFrame >= ah.Frame || spellTail)
            {
                // 台湾 THumActor.Run@2925-2934：本人动作播到 endframe 后不立刻清零，
                //   if FrmMain.ServerAcceptNextAction then begin CurrentAction := 0; BoUseMagic := FALSE end
                //   （他人侧无条件清零）。ServerAccept = ClMain.pas@3536 not ActionLock，超 10 秒兜底。
                // 本地原先一播完立刻回站立，挥刀/施法没有收势区间（G4）。这里冻在末帧等放行。
                if (ServerAccept != null && !ServerAccept())
                {
                    AnimFrame = ah.Frame - 1;                          // 保持 endframe（原文停在最后一帧）
                    if (_rushToX >= 0) { GridX = _rushToX; GridY = _rushToY; }   // 冲撞位移补到终点
                    return;
                }
                _actingOnce = false;
                // 台湾 THumActor.Run@2927-2929：`if FrmMain.ServerAcceptNextAction then begin
                //   CurrentAction := 0; BoUseMagic := FALSE end` —— 放行与清施法标记在同一处。
                // BoUseMagic 只有 SM_SPELL 会置 TRUE，这里无条件清等价（@2933 他人侧也是无条件清）。
                // CurEffFrame 不在这里清 —— 台湾只在下一条 SM_SPELL 的 @2704 归 0。
                BoUseMagic = false;
                // 台湾 THumActor.Run@2935：动作播完这里还有一句 BoHitEffect := FALSE。
                // 本地此前只在「收到下一发攻击消息」时清（Game1 的 SM_*HIT 分支），
                // 中间夹一次受击/走路就会把上一发的打击光效带过去。
                BoHitEffect = false;
                // 台湾 Actor.pas@2268-2273 / @2308-2311：冲撞与后退播完各自起算眩晕时间，
                // 期间 ClMain.pas@3553 CanNextAction 不放行，也就是收到新的移动回包也不能马上动。
                if (_onceKind == ActionKind.RushLeft || _onceKind == ActionKind.RushRight)
                {
                    _dizzyStart = Environment.TickCount64;
                    _dizzyTime = 300;
                }
                else if (_onceKind == ActionKind.Walk && BoBackStep)
                {
                    _dizzyStart = Environment.TickCount64;
                    _dizzyTime = 1000;
                    BoBackStep = false;
                }
                if (_rushToX >= 0) { GridX = _rushToX; GridY = _rushToY; }   // 收尾精确落格
                _rushFromX = _rushFromY = _rushToX = _rushToY = -1;
                if (_onceKind == ActionKind.Die)
                {
                    _dead = true;
                    AnimFrame = ah.Frame - 1; // 台湾尸体保持最后一帧
                }
                else
                {
                    Action = ActionKind.Stand;
                    AnimFrame = 0;
                    _animMs = 0;
                }
                // 台湾 ProcMsg@1204-1211：动作一结束（CurrentAction 归 0）立刻消费 MsgList 队首
                PumpPending();
            }
            else if (_rushToX >= 0)
            {
                // 台湾 Move()@2250-2252：位移跟着动作帧一起走（Shift 每帧一次），
                // 所以 3 帧冲撞就是「这一格分 3 帧滑过去」，而不是先落格再播帧。
                float t = AnimFrame / (float)Math.Max(1, ah.Frame);
                GridX = _rushFromX + (_rushToX - _rushFromX) * t;
                GridY = _rushFromY + (_rushToY - _rushFromY) * t;
            }
            return;
        }
        if (_dead) return; // 死亡状态冻结（等 Revive）

        // 台湾 PlayScn.pas@788-792：`if movetick then actor.LockEndFrame := FALSE;
        //   if not actor.LockEndFrame then begin actor.ProcMsg; … actor.Move … actor.Run end`
        // 锁着的时候这个 actor 完全不推进也不发下一步；解锁时刻对齐到 100ms 的 movetick 边界。
        if (_lockEndFrame)
        {
            if (Environment.TickCount64 < _lockEndFrameUntil) return;   // 仍锁着：冻在末帧
            _lockEndFrame = false;
            AnimFrame = 0;
            _animMs = 0;
            _stepProgress = 0;
            // 台湾 PlayScn.pas@789 `if not actor.LockEndFrame then begin actor.ProcMsg; … actor.Move … end`：
            // 解锁时先消费消息队列（受击优先播），再决定要不要发下一步 —— 队列里有动作就不发。
            PumpPending();
            if (!_actingOnce && TargetX >= 0 &&
                ((int)MathF.Round(GridX) != TargetX || (int)MathF.Round(GridY) != TargetY))
                TryNextStep();          // 解锁后发起下一步（台湾 ProcMsg）
            // 台湾 PlayScn.pas@788-792：解锁与推帧发生在**同一个 movetick** 里 ——
            //   @788 if movetick then actor.LockEndFrame := FALSE;
            //   @790 actor.ProcMsg;
            //   @791 if movetick then
            //   @792    if actor.Move (MoveStepCount) then begin Inc (i); continue; end;
            // 而 Move@2243-2244 的第一件事就是 `if currentframe < endframe then Inc (currentframe)`，
            // 所以刚解锁的那一个 tick 就把「新一步的第 1 帧」推出来了，不存在「解锁后再等一个 100ms 边界」。
            // 本地此前在解锁块里把 _animMs 清成 0，必须再累加到 100 才会推第 1 帧，于是每步多出一段
            // 完全静止的空等：6 帧 600ms + 锁 100ms + 空等 100ms = 800ms，而台湾是 600ms，
            // 慢了整整三分之一 —— 连续走 / 跑时每一步末尾都要顿一下，就是残留的「卡顿感」。
            // 这里把 _animMs 直接给满一个周期，让解锁当帧就推出第 1 帧，与台湾一致。
            if (_stepActive && _stepProgress == 0) _animMs = 100.0;
        }

        if (IsMoving || _stepProgress > 0 || _stepActive) // 目标取消后当前步仍走完（台湾 TargetX:=-1 只停后续步）
        {
            // 台湾 TActor.Move@2243-2252 由 PlayScn.pas@771 的 movetick 驱动：每 100ms 推进 1 帧。
            // Run@2063-2068 对 WALK/BACKSTEP/RUN/RUSH/RUSHKUNG 直接 exit，所以
            // HA.ActWalk.ftime=90 / ActRun.ftime=120 对移动根本无效（usetick/maxtick/curtick
            // 在整份源码里只有赋值、无任何读取，是死字段，不必实现）。
            var a = Actions[(int)Action];
            _animMs += gt.ElapsedGameTime.TotalMilliseconds;
            while (_animMs >= 100.0)
            {
                _animMs -= 100.0;
                _stepProgress++;
            }
            if (_stepProgress >= a.Frame)
            {
                GridX = _toX;
                GridY = _toY; // 一步落格（台湾 XX/YY 推进 movestep）
                _stepActive = false;   // 服务器驱动的单步动画到此结束，等下一个回包
                // 台湾 Actor.pas@2258（本人）/ @2261-2264（他人）：走完一步置 LockEndFrame，
                // 冻结末帧到下一个 100ms movetick 边界才解锁（PlayScn.pas@788）。
                _lockEndFrame = true;
                _lockEndFrameUntil = (Environment.TickCount64 / 100 + 1) * 100;
                _smoothMoveTime = Environment.TickCount64;   // 台湾 @2259/@2264：走完一步即记录停步时刻
                AnimFrame = a.Frame - 1;
                _animMs = 0;
                if (TargetX >= 0 && (int)MathF.Round(GridX) == TargetX && (int)MathF.Round(GridY) == TargetY)
                {
                    CancelMove(); // 到达目标 → 站立（台湾 CurrentAction:=0）
                }
            }
            else
            {
                // 台湾 Actor.pas@2233-2252：Move 里 `prv := currentframe` → `Inc (currentframe)` →
                // `curstep := currentframe - startframe + 1` → `Shift (Dir, movestep, curstep, maxstep)`。
                // 而那一步 Inc 之后 currentframe 才等于 startframe，也就是**推第 1 帧时 af = 0**，
                // 绘制取的是本方向动作段的第一张图。
                // 本地 _stepProgress 同时兼作「位移进度」和「帧号」，推第 1 帧后它已经是 1，
                // 直接拿去当 AnimFrame 会从第 2 张图起播；落格时又强设成 Frame-1，
                // 于是整步实际画的是 1,2,3,4,5,5 —— 少一张首帧、末帧重复一遍，走起来就不自然。
                // 位移进度仍用 _stepProgress（对应 curstep 1..6），帧号必须回退一位（对应 af 0..5）。
                AnimFrame = Math.Max(0, _stepProgress - 1);
                // 帧内插值（台湾 Shift：位置 = 起点 + 步进 * (cur/max)）
                float t = _stepProgress / (float)a.Frame;
                GridX = _fromX + (_toX - _fromX) * t;
                GridY = _fromY + (_toY - _fromY) * t;
            }
        }
        else
        {
            // 台湾 TActor.Update@1697-1701：WarMode 保持 4 秒，期间静止帧是 ActWarMode(192 + Dir) 单帧；
            // 超时才回 ActStand。本地原来一律回 Stand，打完立刻松手站好，动作断得很突兀。
            if (_warMode && Environment.TickCount - _warModeTime > 4000) _warMode = false;
            if (_warMode)
            {
                Action = ActionKind.WarMode;
                AnimFrame = 0;
                _animMs = 0;
            }
            else
            {
                Action = ActionKind.Stand;
                // 台湾 THumActor.Run@2969-2979：静止分支外层 if GetTickCount - smoothmovetime > 200
                // —— 刚停步的头 200ms 里连站立帧都不推（内层才是 if GetTickCount - defframetime > 500
                // 的 Inc(currentdefframe) + DefaultMotion）。本地原先直接进 500ms 推进（G6）
                if (Environment.TickCount64 - _smoothMoveTime <= 200)
                {
                    AnimFrame = 0;
                    _animMs = 0;
                    return;
                }
                // 站立：方向固定（台湾站立不面向鼠标——方向只在右键转向/移动/攻击时改变，MouseMove 不转向）
                // 站立动画帧推进：台湾 TActor.Run@2163-2168 用 defframetime = 500 递增 currentdefframe，
                // 与 HA.ActStand.ftime(200) 完全无关；本地原来按 200 推，站立呼吸快 2.5 倍。
                var a = Actions[(int)Action];
                _animMs += gt.ElapsedGameTime.TotalMilliseconds;
                if (_animMs >= 500)
                {
                    _animMs -= 500;
                    AnimFrame = (AnimFrame + 1) % a.Frame;
                }
            }
        }
    }

    /// <summary>发起下一步：直走（walk 1 格 / run 2 格）→ 绕行（PrivDir 逆时针 → NextDir 顺时针）→ 转向目标方向停
    /// （对照台湾 ClMain.pas ProcessActionMessages 1633-1725 + PlayScn.pas CanRun）</summary>
    private void TryNextStep()
    {
        if (!IsMoving) return;
        int cx = (int)MathF.Round(GridX);
        int cy = (int)MathF.Round(GridY);
        int dir = GetNextDirection(cx, cy, TargetX, TargetY);
        _stepDir = dir;

        if (_runStep)
        {
            // caRun（台湾 1694-1724）：CanRun = CanWalk(下步) and CanWalk(目标)；不可跑则回退走 1 格（LB_WALK）
            if (CanRun(cx, cy, dir, out int rx, out int ry))
            {
                StartStep(cx, cy, rx, ry, dir, run: true);
                return;
            }
        }

        // caWalk（台湾 1641-1689）：
        int nx = cx, ny = cy;
        GetNextPosXY(dir, ref nx, ref ny);
        if (Walkable(nx, ny))
        {
            StartStep(cx, cy, nx, ny, dir, run: false);
            return;
        }
        // 直走被挡：先试逆时针绕行（台湾 PrivDir），再试顺时针（NextDir）
        int adir = PrivDir(dir);
        int ax = cx, ay = cy;
        GetNextPosXY(adir, ref ax, ref ay);
        if (Walkable(ax, ay))
        {
            StartStep(cx, cy, ax, ay, adir, run: false);
            return;
        }
        adir = NextDir(dir);
        ax = cx; ay = cy;
        GetNextPosXY(adir, ref ax, ref ay);
        if (Walkable(ax, ay))
        {
            StartStep(cx, cy, ax, ay, adir, run: false);
            return;
        }
        // 无路可走：转向目标方向站立（台湾 1681-1685 mdir <> Dir 则 CM_TURN）
        int mdir = GetNextDirection(cx, cy, TargetX, TargetY);
        if (mdir != Dir) Dir = mdir;
        CancelMove();
    }

    /// <summary>开始一步（台湾 Shift(Dir, movestep) 初始化：startframe..endframe 6 帧）</summary>
    private void StartStep(int fx, int fy, int tx, int ty, int dir, bool run)
    {
        _fromX = fx; _fromY = fy;
        _toX = tx; _toY = ty;
        _stepDir = dir;
        Dir = dir; // 移动方向 = 步进方向（台湾角色面向移动方向）
        _runStep = run;
        Action = run ? ActionKind.Run : ActionKind.Walk;
        _stepProgress = 0;
        // 同上：首帧位移对齐 100ms 节拍（台湾 movetick），起新步不再空等满 100ms。
        _animMs = 100.0 - (Environment.TickCount64 % 100);
        AnimFrame = 0;
    }

    /// <summary>
    /// 台湾 PlayScn.pas@1637-1642 TPlayScene.CanWalk：
    /// Result := FALSE; if Map.CanMove(mx,my) then Result := not CrashMan (mx, my);
    /// 本地 Game1.CanWalkCell 已按这个语义实现，但 HumPlayer 内部的走/跑判定
    /// （TryNextStep、CanRun）此前只判 Map.CanMove，于是跑步能穿过站在中间格的其他角色（G5）。
    /// 这里统一走 CellBlocked 注入的 CrashMan。
    /// </summary>
    private bool Walkable(int x, int y)
    {
        if (_map == null || x < 0 || y < 0 || x >= _mapW || y >= _mapH) return false;
        if (!_map.CanMove(x, y)) return false;
        return CellBlocked == null || !CellBlocked(x, y);
    }

    /// <summary>台湾 PlayScn.CanRun：下步格可走 且 目标格可走（跑 2 格）</summary>
    private bool CanRun(int cx, int cy, int dir, out int rx, out int ry)
    {
        rx = cx; ry = cy;
        GetNextRunXY(dir, ref rx, ref ry);
        if (rx < 0 || ry < 0 || rx >= _mapW || ry >= _mapH) return false;
        int mx = cx, my = cy;
        GetNextPosXY(dir, ref mx, ref my);
        return Walkable(mx, my) && Walkable(rx, ry);
    }

    // 地图引用（CanRun/绕行判定用；由 Game1 每次 Update 前注入）
    private MapFile _map;
    private int _mapW, _mapH;
    public void BindMap(MapFile map)
    {
        _map = map;
        _mapW = map.Width;
        _mapH = map.Height;
    }

    /// <summary>台湾 ClFunc.pas GetNextDirection 直译（带 2 格对齐：横竖距>2 时优先直线逼近）</summary>
    public static int GetNextDirection(int sx, int sy, int dx, int dy)
    {
        int flagx, flagy;
        if (sx < dx) flagx = 1;
        else if (sx == dx) flagx = 0;
        else flagx = -1;
        if (Math.Abs(sy - dy) > 2 && sx >= dx - 1 && sx <= dx + 1) flagx = 0;

        if (sy < dy) flagy = 1;
        else if (sy == dy) flagy = 0;
        else flagy = -1;
        if (Math.Abs(sx - dx) > 2 && sy > dy - 1 && sy <= dy + 1) flagy = 0;

        if (flagx == 0 && flagy == -1) return DR_UP;
        if (flagx == 1 && flagy == -1) return DR_UPRIGHT;
        if (flagx == 1 && flagy == 0) return DR_RIGHT;
        if (flagx == 1 && flagy == 1) return DR_DOWNRIGHT;
        if (flagx == 0 && flagy == 1) return DR_DOWN;
        if (flagx == -1 && flagy == 1) return DR_DOWNLEFT;
        if (flagx == -1 && flagy == 0) return DR_LEFT;
        return DR_UPLEFT; // -1,-1
    }

    /// <summary>走 1 格（台湾 GetNextPosXY）</summary>
    public static void GetNextPosXY(int dir, ref int x, ref int y)
    {
        switch (dir)
        {
            case DR_UP: y -= 1; break;
            case DR_UPRIGHT: x += 1; y -= 1; break;
            case DR_RIGHT: x += 1; break;
            case DR_DOWNRIGHT: x += 1; y += 1; break;
            case DR_DOWN: y += 1; break;
            case DR_DOWNLEFT: x -= 1; y += 1; break;
            case DR_LEFT: x -= 1; break;
            case DR_UPLEFT: x -= 1; y -= 1; break;
        }
    }

    /// <summary>跑 2 格（台湾 GetNextRunXY）</summary>
    public static void GetNextRunXY(int dir, ref int x, ref int y)
    {
        switch (dir)
        {
            case DR_UP: y -= 2; break;
            case DR_UPRIGHT: x += 2; y -= 2; break;
            case DR_RIGHT: x += 2; break;
            case DR_DOWNRIGHT: x += 2; y += 2; break;
            case DR_DOWN: y += 2; break;
            case DR_DOWNLEFT: x -= 2; y += 2; break;
            case DR_LEFT: x -= 2; break;
            case DR_UPLEFT: x -= 2; y -= 2; break;
        }
    }

    public static int PrivDir(int ndir) => ndir - 1 < 0 ? 7 : ndir - 1; // 逆时针
    public static int NextDir(int ndir) => ndir + 1 > 7 ? 0 : ndir + 1; // 顺时针

    /// <summary>
    /// 鼠标方位 → 8 向。原点必须是角色在屏幕上的真实锚点 (390,176 @800x600)，
    /// 不是屏幕几何中心 (400,300)：原来用 ScreenW/2、ScreenH/2 会让判定整体下偏约 124px，
    /// 只是 8 扇区容错大才没显形，分辨率放大后偏差会成比例变大。
    /// </summary>
    public int DirFromMouse(int mx, int my, int anchorX, int anchorY)
    {
        int dx = mx - anchorX;
        int dy = my - anchorY;
        if (Math.Abs(dx) < 14 && Math.Abs(dy) < 10) return -1; // 脚下区域
        // 屏幕 y 向下，台湾方向顺时针：0=上 1=右上 2=右 3=右下 4=下 5=左下 6=左 7=左上
        double ang = Math.Atan2(dy, dx); // 0=右, π/2=下
        // 扇区 [0,8)：0=右 1=右下 2=下 3=左下 4=左 5=左上 6=上 7=右上
        int sector = (int)Math.Floor((ang + Math.PI / 8) / (Math.PI / 4) + 8) % 8;
        int[] map = { DR_RIGHT, DR_DOWNRIGHT, DR_DOWN, DR_DOWNLEFT, DR_LEFT, DR_UPLEFT, DR_UP, DR_UPRIGHT };
        return map[sector];
    }

    /// <summary>当前帧索引（台湾：BodyOffset(=HUMANFRAME*Dress) + start + Dir*(frame+skip) + 帧内）</summary>
    public int CurrentFrame
    {
        get
        {
            var a = Actions[(int)Action];
            return BodyOffset + a.Start + Dir * (a.Frame + a.Skip) + AnimFrame;
        }
    }

    /// <summary>
    /// 绘制 —— 逐句照 <c>Actor.pas @3009-3045 THumActor.DrawChr</c> 的层序：
    /// <code>
    /// 3029 if (wpord = 0) and (Weapon >= 2) and (WeaponSurface &lt;&gt; nil) then   武器（身后，被身体遮）
    /// 3035 if BodySurface &lt;&gt; nil then                                         身体
    /// 3037 if HairSurface &lt;&gt; nil then                                         头发（身体之上）
    /// 3041 if (wpord = 1) and (Weapon >= 2) and (WeaponSurface &lt;&gt; nil) then   武器（身前）
    /// </code>
    /// 格左上角为基准 + 帧锚点 Px/Py（台湾 @3036/3038/3042 的 `dx + px`、`dx + hpx`、`dx + wpx`）——
    /// **三层各用自己 wil 帧头的 Px/Py**，不是共用一个锚点。
    /// 武器层按 WORDER[Sex, currentframe] 决定前后（本地 WordOrder.Table）。
    /// </summary>
    /// <summary>
    /// 触发说话（台湾 Actor.pas @2373 `SayTime := GetTickCount`，Saying[] 由服务器 SM_SAYMSG 填充）。
    /// DrawScrn.pas @337-348 按 SayLineCount 逐行绘制、行距 14、每行 SayWidths[i] 居中，存活 4 秒（@335）。
    /// 这里按 '\' 拆行，与 NameTextOut @245 GetValidStr3 同一切分规则，上限 11 行（@243）。
    /// </summary>
    public void Say(string text)
    {
        SayText = text ?? "";
        SayTime = (uint)Environment.TickCount;
        SayLineCount = 0;
        if (SayText.Length == 0) return;
        string[] parts = SayText.Split('\\');
        SayLineCount = Math.Min(parts.Length, 11);
        for (int i = 0; i < SayLineCount; i++) SayLines[i] = parts[i];
    }

    /// <summary>
    /// 台湾 Actor.pas@1601-1633 GetDrawEffectValue：逐条覆盖赋值，后者覆盖前者。
    /// if (FocusCret = self) or (MagicTarget = self) then ceff := ceBright;
    /// if State and $80000000 &lt;&gt; 0 then ceff := ceGreen;
    /// if State and $40000000 &lt;&gt; 0 then ceff := ceRed;
    /// if State and $20000000 &lt;&gt; 0 then ceff := ceBlue;
    /// if State and $10000000 &lt;&gt; 0 then ceff := ceYellow;
    /// if State and $08000000 &lt;&gt; 0 then ceff := ceFuchsia;
    /// if State and $04000000 &lt;&gt; 0 then ceff := ceGrayScale;
    /// 第一档 ceBright（鼠标指向的角色 / 当前施法目标提亮）依赖 FocusCret/MagicTarget，
    /// 本地没有这两个概念（_focusItem 只覆盖地面物品），该档暂缺；其余 6 档按状态位照抄（G1）。
    /// </summary>
    public ColorEffect GetDrawEffectValue()
    {
        ColorEffect ceff = ColorEffect.None;
        if ((Status & unchecked((int)0x80000000)) != 0) ceff = ColorEffect.Green;
        if ((Status & 0x40000000) != 0) ceff = ColorEffect.Red;
        if ((Status & 0x20000000) != 0) ceff = ColorEffect.Blue;
        if ((Status & 0x10000000) != 0) ceff = ColorEffect.Yellow;
        if ((Status & 0x08000000) != 0) ceff = ColorEffect.Fuchsia;
        if ((Status & 0x04000000) != 0) ceff = ColorEffect.GrayScale;
        return ceff;
    }

    /// <summary>
    /// 台湾 <c>PlayScn.pas@1575-1592 IsSelectMyself</c> → <c>TActor.CheckSelect@1532-1546</c>：
    /// 鼠标像素相对**自己身体图左上角**（格左上角 + 该帧 Px/Py）的偏移，要求
    /// 本点不透明，且上下左右四邻都不透明。
    /// 台湾那句 <c>if Myself.YY = k</c> 的格循环只是从 ActorList 里筛出自己（
    /// <c>for k:=ccy+2 downto ccy-1</c>），这里对象本来就是自己，不需要。
    /// 位置基准与 <see cref="Draw"/> 完全同式，避免两处各算一套。
    /// </summary>
    public bool SelectAtScreen(int mx, int my, float camX, float camY)
    {
        if (_hum == null) return false;
        int idx = CurrentFrame;
        WilFrame f = _hum.GetFrame(idx);
        int sx = (int)(GridX * MapFile.UnitX - camX) + f.Px;
        int sy = (int)(GridY * MapFile.UnitY - camY) + f.Py;
        int dx = mx - sx, dy = my - sy;
        return _hum.IsOpaque(idx, dx, dy)
            && _hum.IsOpaque(idx, dx - 1, dy) && _hum.IsOpaque(idx, dx + 1, dy)
            && _hum.IsOpaque(idx, dx, dy - 1) && _hum.IsOpaque(idx, dx, dy + 1);
    }

    public void Draw(SpriteBatch sb, float camX, float camY)
    {
        int idx = CurrentFrame;
        float baseX = GridX * 48f - camX;      // 格左上角 x（台湾 dx 基准）
        float baseY = GridY * 32f - camY;      // 格左上角 y（台湾 dy 基准）

        // 台湾 currentframe 是"套内帧号"(0..599)，不含 BodyOffset；发型号、武器号、WORDER 都用它
        int rel = idx - BodyOffset;
        int wpord = 0;
        if (rel >= 0 && rel <= 599) wpord = WordOrder.Table[Sex, rel];

        // 台湾 Actor.pas@1550-1552 DrawEffSurface：State and $00800000 → blend := TRUE，
        //   cliUtil.pas@945 blendmode=0 → Color256Mix（50% 混色表）→ 隐身就是 50% 半透明。
        // MonoGame 走 premultiplied AlphaBlend，正确写法是 Color.White * 0.5f（RGB 与 A 同步减半）。
        Color tint = ((Status & 0x00800000) != 0) ? Color.White * 0.5f : Color.White;
        // 台湾 Actor.pas@3022 取 ceff、@3036（身体）与 @3038（头发）按它上色；
        // @3030/@3042 的武器两层传的是 ceNone —— 染色不作用于武器（G1）
        ColorEffect ceff = GetDrawEffectValue();

        if (wpord == 0) DrawWeapon(sb, baseX, baseY, rel, tint); // @3029-3033：武器在身体之前画（被身体遮）

        Texture2D tex = _hum.GetTextureTinted(_device, idx, ceff);
        WilFrame f = _hum.GetFrame(idx);
        LastFramePy = f.Py;                                                    // 供说话/血条定位
        sb.Draw(tex, new Vector2(baseX + f.Px, baseY + f.Py), tint);   // @3035-3036

        DrawHair(sb, baseX, baseY, rel, tint, ceff);                           // @3037-3038

        if (wpord == 1) DrawWeapon(sb, baseX, baseY, rel, tint); // @3041-3045：武器在身体/头发之后画

        DrawSelfSpellBody(sb, baseX, baseY);                     // @3064-3076：施法本体魔法帧

        DrawWeaponBreakEffect(sb, baseX, baseY);                 // @3110-3119：武器破损光效（DrawChr 最后一块）
    }

    /// <summary>头发层（台湾 @3003-3005 取帧、@3037-3038 绘制）：HairOffset + currentframe，位置 dx+hpx, dy+hpy。
    /// `HairOffset = -1` 表示光头（`@1486`），不画。</summary>
    private void DrawHair(SpriteBatch sb, float baseX, float baseY, int rel, Color tint, ColorEffect ceff)
    {
        if (_hair == null || HairOffset < 0) return;
        int hidx = HairOffset + rel;
        if (hidx < 0 || hidx >= _hair.ImageCount) return;
        Texture2D htex = _hair.GetTextureTinted(_device, hidx, ceff);   // @3038：头发按 ceff 上色
        WilFrame hf = _hair.GetFrame(hidx);
        sb.Draw(htex, new Vector2(baseX + hf.Px, baseY + hf.Py), tint);
    }

    /// <summary>武器层（台湾 @3006 + @3030/@3042：WeaponOffset + currentframe，位置 dx+wpx, dy+wpy）</summary>
    private void DrawWeapon(SpriteBatch sb, float baseX, float baseY, int rel, Color tint)
    {
        if (_weapon == null || WeaponIdx < 2) return; // 台湾 @3029：Weapon >= 2
        int widx = WeaponOffset + rel;
        if (widx < 0 || widx >= _weapon.ImageCount) return;
        Texture2D wtex = _weapon.GetTexture(_device, widx);
        WilFrame wf = _weapon.GetFrame(widx);
        sb.Draw(wtex, new Vector2(baseX + wf.Px, baseY + wf.Py), tint);
    }

    /// <summary>
    /// 台湾 THumActor.DrawChr@3063-3076「付过 瓤苞」——施法本体魔法帧，本人与他人同一个绘制函数：
    /// <code>
    /// if BoUseMagic and (CurMagic.EffectNumber &gt; 0) then begin
    ///    if CurEffFrame in [0..SpellFrame-1] then begin
    ///       GetEffectBase (CurMagic.EffectNumber-1, 0, wimg, idx);
    ///       idx := idx + CurEffFrame;
    ///       if wimg &lt;&gt; nil then d := wimg.GetCachedImage (idx, ax, ay);
    ///       if d &lt;&gt; nil then
    ///          DrawBlend (dsurface, dx + ax + ShiftX, dy + ay + ShiftY, d, 1);   // blendmode 1 = Color256Anti = Screen
    ///    end;
    /// end;
    /// </code>
    /// 绘制位置取**该帧自己**的 Px/Py（原文 `d.GetXY` 出来的 ax/ay），不是角色身体帧的锚点 ——
    /// 与护体气泡（MAGBUBBLEBASE）同理。帧基址与图库走 <c>magiceff.pas@270-295 GetEffectBase</c> 的 mtype=0 分支。
    /// 远端那一份在 <c>Game1.DrawRemoteActor</c> 里（l122 前已补）；本人侧此前完全没有这一层，
    /// 所以「别人看得到你施法身上的图案、你自己看不到」。
    /// </summary>
    private void DrawSelfSpellBody(SpriteBatch sb, float baseX, float baseY)
    {
        if (!BoUseMagic || SpellEffectNumber <= 0) return;          // @3064
        if (CurEffFrame < 0 || CurEffFrame > SpellFrame - 1) return; // @3065 `in [0..SpellFrame-1]`

        int mi = SpellEffectNumber - 1;
        int effBase = (mi >= 0 && mi < MagicEff.EffectBaseTab.Length)
            ? MagicEff.EffectBaseTab[mi] : 0;
        WilLibrary lib = Magic;
        // magiceff.pas@270-295 GetEffectBase mtype=0：mag in [33,34,35,8,27] → WMagic2
        if (mi == 33 || mi == 34 || mi == 35 || mi == 8 || mi == 27) lib = Magic2;
        if (lib == null) return;

        int idx = effBase + CurEffFrame;
        if (idx < 0 || idx >= lib.ImageCount) return;               // @3070 d = nil 时不画

        WilFrame f = lib.GetFrame(idx);
        sb.End();
        sb.Begin(blendState: Game1.BlendScreen, samplerState: SamplerState.PointClamp);
        sb.Draw(lib.GetTexture(_device, idx), new Vector2(baseX + f.Px, baseY + f.Py), Color.White);
        sb.End();
        sb.Begin(samplerState: SamplerState.PointClamp);
    }

    /// <summary>
    /// 台湾 THumActor.DrawChr@3110-3119（原文是 DrawChr 的最后一块，在武器之后）：
    /// if BoWeaponEffect then begin
    ///    idx := WPEFFECTBASE + Dir * 10 + CurWpEffect;              // WPEFFECTBASE = 3750（@30）
    ///    d := FrmMain.WMagic.GetCachedImage(idx, ax, ay);
    ///    if d &lt;&gt; nil then
    ///       DrawBlend(dsurface, dx + ax + ShiftX, dy + ay + ShiftY, d, 1);  // blendmode 1 = Color256Anti = Screen
    /// end;
    /// 帧序 0..4 由 Run@2866-2873 每 120ms 推进，到 MAXWPEFFECTFRAME(5) 时 BoWeaponEffect 归 FALSE。
    /// </summary>
    private void DrawWeaponBreakEffect(SpriteBatch sb, float baseX, float baseY)
    {
        if (!BoWeaponEffect || Magic == null) return;
        int widx = WpEffectBase + Dir * 10 + CurWpEffect;
        if (widx < 0 || widx >= Magic.ImageCount) return;   // @3115 d = nil 时不画
        WilFrame wf = Magic.GetFrame(widx);
        sb.End();
        sb.Begin(blendState: Game1.BlendScreen, samplerState: SamplerState.PointClamp);
        sb.Draw(Magic.GetTexture(_device, widx), new Vector2(baseX + wf.Px, baseY + wf.Py), Color.White);
        sb.End();
        sb.Begin(samplerState: SamplerState.PointClamp);
    }
}
