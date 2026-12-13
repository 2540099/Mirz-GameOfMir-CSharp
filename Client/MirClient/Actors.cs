using System;
using System.Collections.Generic;

namespace MirClient;

/// <summary>
/// 台湾 <c>Actor.pas</c> 里视野内另一个角色（TActor / THumActor）的协议状态子集。
///
/// 只承载「服务端确实下发过的字段」：坐标/方向/Feature/Status/HP/MP/名字/名字色/说话/光源/血条开关。
/// 动作帧不在这里推进 —— 绘制侧按 <see cref="Action"/> + <see cref="ActTick"/> 自行推算，
/// 因为台湾的帧推进是 Actor.pas 内部计时，协议只负责"发生什么动作"。
/// </summary>
public sealed class RemoteActor
{
    /// <summary>台湾 msg.Recog / Myself.RecogId —— 服务器分配的对象号。</summary>
    public int Recog;
    public int X, Y;
    /// <summary>方向 0..7（ClFunc.pas DR_*）。</summary>
    public int Dir;
    /// <summary>台湾 TActor.Feature（整包 32 位，按 FeatureBits 拆 Dress/Weapon/Hair/Race）。</summary>
    public int Feature;
    public int Status;

    public string UserName = "";
    /// <summary>台湾 DescUserName：名字前缀（行会名/封号），绘制时 DescUserName + '\' + UserName。</summary>
    public string DescUserName = "";
    public int NameColor = 0xFFFFFF;

    public int Hp, MaxHp, Mp, MaxMp;
    public bool BoOpenHealth;
    public bool BoInstanceOpenHealth;
    public int OpenHealthStart, OpenHealthTime;

    /// <summary>受击后才点亮头顶文字血量：平时不显示，收到 SM_STRUCK（被攻击）后置 true；
    /// 与血条开关无关，只控制血条上方的 `Hp/MaxHp/Level` 文字标签。</summary>
    public bool BoShowHpText;

    /// <summary>台湾 ChrLight（SM_CHANGELIGHT 直接改这个）。</summary>
    public int ChrLight;

    /// <summary>台湾 THumActor.MagLight：施法时的魔法光（0..5），由魔法特效 2..4 设。</summary>
    public int MagLight;

    public bool Dead;
    public bool Skeleton;

    /// <summary>SM_BREAKWEAPON 到达标记。台湾没有这个字段（@4559 只调 DoWeaponBreakEffect），
    /// 本地保留作留档，目前无读取点。</summary>
    public bool BrokenWeapon;

    /// <summary>台湾 THumActor.BoWeaponEffect：
    /// <c>DoWeaponBreakEffect@2839-2843</c> 置 TRUE 且 CurWpEffect 归 0；
    /// <c>Run@2866-2873</c> 每 120ms Inc(CurWpEffect)，到 <c>MAXWPEFFECTFRAME(5)</c> 时归 FALSE
    /// （所以实际播 0..4 五帧，总 5×120 = 600ms）。只对 THumActor（人形）有效，怪物/NPC 没有。</summary>
    public bool BoWeaponEffect;
    /// <summary>台湾 THumActor.CurWpEffect：0..4，绘制帧 <c>WPEFFECTBASE(3750) + Dir*10 + CurWpEffect</c>。</summary>
    public int CurWpEffect;
    public long WpEffectTime;

    /// <summary>台湾 THumActor.DoWeaponBreakEffect@2839-2843 原文两行。</summary>
    public void StartWeaponBreakEffect()
    {
        BoWeaponEffect = true;
        CurWpEffect = 0;
    }

    /// <summary>SM_STRUCK 的 damage（Series）与效果参数（lTag2），绘制伤害数字用。</summary>
    public int StruckDamage;
    public int EffectParam;

    /// <summary>台湾 Actor.pas TChrMsg 进 MsgList 的一条（@904-918 SendMsg 打包）。
    /// Ident 用于 @920-952 UpdateMsg 的同类去重；Apply 是这条消息真正落地时的赋值
    /// （对应 @1204-1265 ProcMsg + @1061-1202 ReadyAction）。
    /// Revives 对应 SM_ALIVE / SM_SKELETON —— 只有它们能在 Death/Skeleton 状态下被处理。</summary>
    public sealed class PendingAct
    {
        public int Ident;
        public Action<RemoteActor> Apply;
        public bool Revives;
    }

    /// <summary>台湾 TActor.MsgList（Actor.pas@917 MsgList.Add / @1204-1265 ProcMsg）：
    /// 所有远端动作消息先入队，@1211 `if CurrentAction &lt;&gt; 0 then break` —— 当前动作没播完就留着；
    /// PlayScn.pas@789 `if not LockEndFrame then ProcMsg` —— 锁期间连取都不取。
    /// UpdateMsg@941-949 对同类 ident 先删再追加（self &lt;&gt; Myself 分支只删第一条）。</summary>
    public readonly List<PendingAct> MsgList = new List<PendingAct>();

    /// <summary>台湾 TActor.SendMsg@904-918：只 Append，不做同类去重。
    /// 远端 actor 的移动 / 转向 / 攻击 / 施法等消息在台湾全走 PlayScn.pas@2049 `actor.SendMsg`，
    /// 也就是这个只入队的版本。队列因此可以累积到 2 条以上，PlayScn.pas@771 的 movetick 里
    /// Move@2229-2232 才可能置 msgmuch（一 tick 推两帧，一步由 600ms 缩到 300ms）。
    /// 本地此前把 UpdateMsg 的「删同类再追加」写进了这里，队列恒为 1 条、msgmuch 永不触发：
    /// 服务端约 305ms 下发一格，本地一步 600ms，每步都被新到达的消息顶掉一条，
    /// 位移只能在 Shift 里跨 2 格一次补齐 —— 召唤神兽跟随的瞬移就是这么来的。</summary>
    public void SendMsg(int ident, Action<RemoteActor> apply, bool revives = false)
    {
        MsgList.Add(new PendingAct { Ident = ident, Apply = apply, Revives = revives });
    }

    /// <summary>台湾 TActor.UpdateMsg@920-952：先删同类、再追加。
    /// 全客户端只有 4 个调用点：ClMain.pas@1678/@1687/@1701 的 Myself.UpdateMsg(CM_WALK / CM_RUN)
    /// 自己走路预测（本地自己的移动不经 MsgList，无对应），以及 ClMain.pas@4507
    /// `actor.UpdateMsg(SM_STRUCK, ...)` —— 连续挨打只保留最新一条，不能排队逐条播。
    /// 自己角色的 @929-931 还会连带清掉 ident 3000-3099（服务器尚未确认的本地预测），
    /// 远端分支 @941-949 只删第一条同类。</summary>
    public void UpdateMsg(int ident, Action<RemoteActor> apply, bool revives = false)
    {
        for (int i = 0; i < MsgList.Count; i++)
        {
            if (MsgList[i].Ident == ident) { MsgList.RemoveAt(i); break; }
        }
        MsgList.Add(new PendingAct { Ident = ident, Apply = apply, Revives = revives });
    }

    /// <summary>台湾 TActor.ProcMsg@1204-1211：CurrentAction 为空时取队首交给 ReadyAction。
    /// Death/Skeleton 状态下 ReadyAction@1074-1194 只处理 SM_ALIVE（@1069-1072 先清 Death）
    /// 与 SM_SKELETON（@1189-1193），其余消息取出后什么都不做、继续取下一条。</summary>
    public void ProcMsg()
    {
        while (MsgList.Count > 0)
        {
            PendingAct m = MsgList[0];
            MsgList.RemoveAt(0);
            if ((Dead || Skeleton) && !m.Revives) continue;
            // 台湾 THumActor.CalcActorFrame@2519-2520：每次动作真正开始都先清掉这两个标志，
            // 之后只有 SM_SPELL（@2704）和 SM_HIT 系（@2650-2675）在 case 里重新置位。
            // 少了这一步，命中光效要等 700ms 窗口过期才灭，而原文是「下一个动作一开始就灭」。
            BoUseMagic = false;
            BoHitEffect = false;
            // 台湾 ReadyAction@1066-1067：动作真正开始时先记下 actbeforex / actbeforey，
            // Move@2274-2283 的 SM_RUSHKUNG 提前回原位要用它们
            ActBeforeX = X; ActBeforeY = Y;
            m.Apply(this);
            return;
        }
    }

    /// <summary>对应 CleanUserMsgs / DelActor 时清空。</summary>
    public void ClearMsgList() { MsgList.Clear(); }

    /// <summary>SM_CHANGEFACE：等待换脸的 recog 与目标 Feature/Status（台湾 WaitForRecogId/WaitForFeature/WaitForStatus）。</summary>
    public int WaitForRecogId;
    public int WaitForFeature;
    public int WaitForStatus;

    /// <summary>SM_DIGUP 的 CurrentEvent（lTag1）。</summary>
    public int CurrentEvent;

    /// <summary>台湾 TActor.BoDigFragment（SM_HEAVYHIT 附 body 时置位，挖肉碎块）。</summary>
    public bool BoDigFragment;

    // ===== 台湾 TActor 音效字段，唯一依据 Actor.pas@887-895（初值）+ @1706-1933（SetSound 赋值）=====
    // 每个字段都是 SoundUtil.PlaySound(idx) 的索引；-1 = 不播。
    /// <summary>Actor.pas@886 BoRunSound：本动作的帧音还没播过。@1937 RunSound 开头置 TRUE，各帧音播完置 FALSE。</summary>
    public bool BoRunSound = true;
    /// <summary>@887 normalsound：怪物走/转身的零星叫声（Random(8)=1 才响）。</summary>
    public int NormalSound = -1;
    /// <summary>@888 footstepsound：脚步声，按本人脚下地表格 BkImg/Area/MidImg/FrImg 推材质，跑动 +2。只对本人计算。</summary>
    public int FootStepSound = -1;
    /// <summary>@889 attacksound：出声音（SM_HIT/THROW/FLYAXE/LIGHTING/DIGDOWN 起始）。</summary>
    public int AttackSound = -1;
    /// <summary>@890 weaponsound：武器挥动音（人形按 weapon div 2 选，怪物按 Appearance 块给）。</summary>
    public int WeaponSound = -1;
    /// <summary>@891 strucksound：挨打音。初值是 s_struck_body_longstick（72），不是 -1。</summary>
    public int StruckSound = SoundSystem.s_struck_body_longstick;
    /// <summary>@892 struckweaponsound：挨打时「打自己的那件武器」相撞的音。</summary>
    public int StruckWeaponSound = -1;
    /// <summary>@893 screamsound：受击喊声（人形按性别 s_man_struck/s_wom_struck）。</summary>
    public int ScreamSound = -1;
    /// <summary>@894 diesound：死亡音（人形按性别 s_man_die/s_wom_die）。</summary>
    public int DieSound = -1;
    /// <summary>@895 die2sound：第二死亡音（仅 Appearance=80 的怪在 NOWDEATH 第 2 帧响）。</summary>
    public int Die2Sound = -1;
    /// <summary>@1904 appearsound：怪物出现音 = 200 + Appearance*10。</summary>
    public int AppearSound = -1;
    /// <summary>@1878-1880 施法三段音：10000 + CurMagic.MagicSerial*10 (+0 起手 / +1 开火 / +2 爆炸)。</summary>
    public int MagicStartSound = -1;
    public int MagicFireSound = -1;
    public int MagicExplosionSound = -1;
    /// <summary>@1845/@1885 MagicStruckSound：被魔法打中（&gt;=1 时普通受击材质音让位）。</summary>
    public int MagicStruckSound;
    /// <summary>台湾 HiterCode：打自己那一下的攻击者 recog（SM_STRUCK 的 wl.lTag1，ClMain.pas@4509 注释「打自己的人的代码」）。</summary>
    public int HiterCode;

    // 音效调度去重（非台湾字段，仅本地用来保证 RunSound「动作落地播一次」、RunActSound「每帧一次」）
    public int LastSndAct = -1;
    public int LastSndTick = -1;
    public int LastSndFrame = -1;

    public string SayText = "";
    /// <summary>台湾 Actor.pas@20 `MAXSAY = 5`：Saying / SayWidths 数组长度是 5，不是 11。</summary>
    public const int MAXSAY = 5;
    /// <summary>台湾 Actor.pas@468 `Saying: array[0..MAXSAY-1] of string`。</summary>
    public string[] SayLines = new string[MAXSAY];
    /// <summary>台湾 Actor.pas@472 `SayLineCount`。</summary>
    public int SayLineCount;
    /// <summary>台湾 Actor.pas@469 `SayWidths`：每行像素宽，绘制时用来水平居中。</summary>
    public int[] SayWidths = new int[MAXSAY];
    /// <summary>台湾 Actor.pas@2373 `SayTime := GetTickCount`：说话 4 秒后消失（DrawScrn.pas@335）。</summary>
    public uint SayTime;
    /// <summary>台湾 Actor.pas@471 SayX/SayY：每帧由 PlayScn.pas@1098-1101 算出的头顶锚点，
    /// 血条（SayX - w/2, SayY - 10）、名字（SayX, SayY + 30）、说话气泡都读它。</summary>
    public int SayX, SayY;

    /// <summary>动作号（Game1.ActorActs 下标）：0 站 / 1 走 / 2 跑 / 3 攻击 / 4 施法 / 5 受伤 / 6 死亡 / 7 坐下
    /// / 8 重击(SM_HEAVYHIT) / 9 大力击(SM_BIGHIT) / 10 冲撞左(SM_RUSH,ActRushLeft) / 11 冲撞右(SM_RUSH,ActRushRight)。</summary>
    public int Action;
    /// <summary>台湾 TActor.RushDir（Actor.pas@2564）：每次 SM_RUSH 在左/右两套帧之间翻转。</summary>
    public int RushDir;
    public int ActFrame;
    public int ActTick;


    /// <summary>台湾 PlayScn.pas@788-790：LockEndFrame 期间整帧跳过 Run，画面停在末帧。
    /// 本地帧号由 elapsed 推算，故用本字段记住被冻结的末帧；解锁时置 -1。</summary>
    public int HoldFrame = -1;
    /// <summary>
    /// 台湾 Actor.pas@531 LockEndFrame（@873 默认 FALSE）+ PlayScn.pas@788：
    /// 走完一步时置 TRUE 冻结末帧，到下一个 100ms movetick 边界才解锁再处理下一步。
    /// 本人(HumPlayer)与远端 actor 是同一套规则，否则 PK 时对手的走停节奏和自己不一致。
    /// </summary>
    public bool LockEndFrame;
    public long LockEndFrameUntil;

    /// <summary>台湾 TActor.RX / RY（Actor.pas@1362-1468 Shift 输岀的渲染基准格；-1 = 未初始化，等同 X/Y）。</summary>
    public int RX = -1, RY = -1;
    /// <summary>台湾 TActor.ShiftX / ShiftY：在上面的基准格基础上叠加的像素偏移（0…一格）。</summary>
    public int ShiftX, ShiftY;
    /// <summary>本次动作是 SM_BACKSTEP（Actor.pas@2288-2321 用 GetBack(Dir) 反着算）。</summary>
    public bool BackStep;
    /// <summary>台湾 TActor.Move@2191-2192 normmove：SM_RUSH / SM_RUSHKUNG 置 TRUE，
    /// 于是 @2245 `if msgmuch and not normmove` 对它们不生效 —— 冲撞本身已是快速位移。
    /// 本地 Action 2 同时承载 SM_RUN 与 SM_RUSHKUNG，只能靠这个标记区分。</summary>
    public bool NormMove;
    /// <summary>本条动作为 SM_RUSHKUNG：台湾 Move@2274-2283 在 currentframe >= endframe - 3
    /// 时把 XX/YY 拉回 actbeforex/actbeforey 并直接 CurrentAction := 0。</summary>
    public bool RushKung;
    /// <summary>台湾 ReadyAction@1066-1067 actbeforex / actbeforey：本动作开始前的位置。</summary>
    public int ActBeforeX = -1, ActBeforeY = -1;

    /// <summary>台湾 Actor.pas@490 BoUseMagic：正在施法。Run@2095-2110 用它决定动作帧何时推进
    /// （CurEffFrame 走到 SpellFrame-2 才放开末两帧），@2131-2157 到 SpellFrame-1 时建特效。</summary>
    public bool BoUseMagic;
    /// <summary>台湾 Actor.pas@503 CurEffFrame：施法特效当前帧（每 tick 恒 +1）。</summary>
    public int CurEffFrame;
    /// <summary>台湾 Actor.pas@504 SpellFrame（默认 DEFSPELLFRAME=10）；@2706-2723 按
    /// EffectNumber 分支：22 → 10、26 → 20、35 → 15、其余 10。</summary>
    public int SpellFrame = 10;
    /// <summary>本次施法消息的 Series（台湾 CurMagic.EffectNumber），@2706-2723 的分支依据。</summary>
    public int SpellEffectNumber;

    /// <summary>台湾 CurMagic.ServerMagicCode：0 = 没有待开火的魔法；SM_SPELL 时置 -1（@1170）；
    /// ProcHurryMsg@1283 收到 SM_MAGICFIRE 置 111，@1296 收到 SM_MAGICFIRE_FAIL 清零。
    /// Run@2135 只有 &gt; 0 才真正建特效。</summary>
    public int MagicServerCode;
    /// <summary>台湾 CurMagic.Target / EffectType / Recusion（ProcHurryMsg@1284-1290）。</summary>
    public int MagicTarget = -1;
    public int MagicEffectType;
    public bool MagicRecusion;

    /// <summary>台湾 Actor.pas@510 GenAniCount / @2849 CurBubbleStruck：护体（STATE_BUBBLEDEFENCEUP）
    /// 的 3 帧循环计数与受击气泡帧，@2860-2865 每 120ms 各 +1（移动类动作也照样推进）。</summary>
    public int GenAniCount;
    public int CurBubbleStruck;
    public long GenAniCountTime;

    /// <summary>台湾 TActor.ProcHurryMsg@1269-1306：每帧扫一遍 MsgList，把 SM_MAGICFIRE /
    /// SM_MAGICFIRE_FAIL **就地**消化（绕过 ProcMsg@1211 的 CurrentAction 门控），处理完从队列删除。
    /// @1282 / @1295 条件是 `CurMagic.ServerMagicCode &lt;&gt; 0` —— 没在施法就原样留在队列里等。</summary>
    public void ProcHurryMsg()
    {
        for (int i = 0; i < MsgList.Count; i++)
        {
            PendingAct m = MsgList[i];
            if (m.Ident != MsgId.SM_MAGICFIRE && m.Ident != MsgId.SM_MAGICFIRE_FAIL) continue;
            if (MagicServerCode == 0) continue;
            m.Apply(this);
            MsgList.RemoveAt(i);
            i--;
        }
    }

    /// <summary>台湾 TActor.WarMode：攻击/重击/施法/投掷后置 TRUE，保持 4 秒（Actor.pas@1697-1701），
    /// 期间静止帧用 ActWarMode(192 + Dir) 的战斗姿态，超时才回 ActStand 的呼吸动画。</summary>
    public bool WarMode;
    public int WarModeTime;

    /// <summary>点到点飞行的目标（SM_FLYAXE / SM_LIGHTING）。</summary>
    public int TargetX = -1, TargetY = -1, TargetRecog;
    public int MagicNum;
    /// <summary>台湾 AxeMon.pas@2086 <c>currentframe-startframe = 4</c> 的一次性触发标记：
    /// 本地按 melapsed/mftime 每帧重算帧号，同一个第 4 帧会持续多个 tick，
    /// 必须记住这一帧已经开过火/播过音，否则一秒会连发十几次。</summary>
    public int LastMagicFrame = -1;

    /// <summary>台湾 Actor.pas@491-493 `BoHitEffect: Boolean; HitEffectNumber: integer`
    /// —— 物理攻击打击光效开关与编号（SM_POWERHIT=1 / LONGHIT=2 / WIDEHIT=3 / FIREHIT=4 / CROSSHIT=6）。
    /// 原文由 CalcActorFrame@2519-2520 每次重算清 FALSE、Run@2935 动作播完清 FALSE，这里用 HitEffectTick 时间窗近似。</summary>
    public bool BoHitEffect;
    public int HitEffectNumber;
    public int HitEffectTick;

    public int Dress, WeaponIdx, Hair, Sex;
    /// <summary>台湾 APPRfeature(cfeature)（Feature.cs@39-40）：怪物外观字 = hair | dress（16 位），SetSound@1904-1910 用它算音效块基址。</summary>
    public int Appearance;

    /// <summary>最近一次收到该 actor 任何消息的 tick（SM_GROUPPOS 的 LastTick 语义）。</summary>
    public int LastTick;

    public void SetFeature(int f)
    {
        Feature = f;
        Hair = FeatureBits.Hair(f);
        Dress = FeatureBits.Dress(f);
        WeaponIdx = FeatureBits.Weapon(f);
        // 台湾 PlayScn.pas@1813-1816：if Race = 0 then Sex := dress mod 2 else Sex := 0。
        // 人形（race=0）的性别位编码在 dress 的最低位，Hair.wil 套号与 Hum.wil 套号都要靠它挑选；
        // 之前漏了这行，远程人形 actor 的 Sex 恒 0，头发/衣服会套错异性套。
        Sex = FeatureBits.Race(f) == 0 ? (Dress & 1) : 0;
        Appearance = FeatureBits.Appr(f);
    }
}

/// <summary>
/// 台湾 Grobal2.pas 里若干"按 sizeof 原样下发"的记录解码器。
///
/// 【事实】服务端（Mir200\ObjBase\TUserHuman.SendItems.cs）用
/// <c>EDCode.EncodeBuffer(ToRecordBytes(in citem), Unsafe.SizeOf&lt;TClientItem&gt;())</c> 发送，
/// 客户端必须用同样的 sizeof 切回来，不能用逐字段可变的解析。
/// 结构声明见 Mir200\Common\Grobal2.cs：TStdItem <c>Pack=4</c>（76B）、TClientItem <c>Pack=4</c>（84B）。
/// </summary>
public static class RecordCodec
{
    /// <summary>sizeof(TClientItem)：TStdItem(76) + MakeIndex(4) + Dura(2) + DuraMax(2) = 84。</summary>
    public const int CLIENT_ITEM_SIZE = 84;
    /// <summary>sizeof(TStdItem)：Name[15] + 字节段 + 4 字节对齐补位 = 76。</summary>
    public const int STD_ITEM_SIZE = 76;
    /// <summary>sizeof(TAbility)（固福2 非 EI）= 40。</summary>
    public const int ABILITY_SIZE = 40;
    /// <summary>sizeof(TCharDesc) = Feature(4) + Status(4) = 8；6bit 后长度 11。</summary>
    public const int CHAR_DESC_SIZE = 8;
    public const int CHAR_DESC_ENC_LEN = 11;   // UpInt(8*4/3)
    /// <summary>sizeof(TMessageBodyWL) = 16；6bit 后 22。</summary>
    public const int BODY_WL_SIZE = 16;
    public const int BODY_WL_ENC_LEN = 22;     // UpInt(16*4/3)
    /// <summary>sizeof(TMessageBodyW) = 8。</summary>
    public const int BODY_W_SIZE = 8;

    public static int U16(byte[] b, int o) => b[o] | (b[o + 1] << 8);
    public static int I32(byte[] b, int o) => BitConverter.ToInt32(b, o);
    public static uint U32(byte[] b, int o) => (uint)I32(b, o);
    public static int U8(byte[] b, int o) => b[o];

    /// <summary>Delphi ShortString[max]：首字节长度，随后固定容量的 ANSI 字符。</summary>
    /// <remarks>
    /// 用 GBK(936) 解，不能用 <c>Ansi.Encoding</c>（那是 cp950 下行通道）。
    /// 本方法的两处调用点（TClientItem.Name 物品名、TMagicInfo.MagicName 魔法名）都属于
    /// 「服务端运行时从本机数据文件读出的内容」：StdItems.txt / Magic.txt 都是 GBK 简体。
    /// 用 cp950 解会得到「韜堍眎 / 踢斐狻(苤講)」这类乱码（Big5 与 GBK 字节区间重叠，
    /// 宽松解码永不抛异常），表现为聊天板里「<乱码> 被发现.」。
    /// </remarks>
    public static string ShortString(byte[] b, int o, int cap)
    {
        int len = b[o];
        if (len <= 0) return "";
        if (len > cap) len = cap;
        return Ansi.GetStringData(b, o + 1, len);
    }

    /// <summary>DecodeBuffer(body, @cu, sizeof(TClientItem)) 的等价：84 字节定长记录。</summary>
    public static ClientItem DecodeClientItem(byte[] b)
    {
        var cu = new ClientItem();
        if (b.Length < CLIENT_ITEM_SIZE) return cu;

        var s = cu.S;
        s.Name = ShortString(b, 0, 14);
        int o = 15;
        s.StdMode = U8(b, o); o += 1;
        s.Shape = U8(b, o); o += 1;
        s.Weight = U8(b, o); o += 1;
        s.AniCount = U8(b, o); o += 1;
        s.SpecialPwr = b[o]; o += 1;          // shortint
        s.ItemDesc = U8(b, o); o += 1;
        s.Looks = U16(b, 22);
        s.DuraMax = U16(b, 24);
        s.AC = U16(b, 26);
        s.MAC = U16(b, 28);
        s.DC = U16(b, 30);
        s.MC = U16(b, 32);
        s.SC = U16(b, 34);
        s.Need = U8(b, 36);
        s.NeedLevel = U8(b, 37);
        s.Price = I32(b, 40);
        s.Stock = I32(b, 44);
        s.AtkSpd = U8(b, 48);
        s.Agility = U8(b, 49);
        s.Accurate = U8(b, 50);
        s.MgAvoid = U8(b, 51);
        s.Strong = U8(b, 52);
        s.Undead = U8(b, 53);
        s.HpAdd = I32(b, 56);
        s.MpAdd = I32(b, 60);
        s.ExpAdd = I32(b, 64);
        s.EffType1 = U8(b, 68);
        s.EffRate1 = U8(b, 69);
        s.EffValue1 = U8(b, 70);
        s.EffType2 = U8(b, 71);
        s.EffRate2 = U8(b, 72);
        s.EffValue2 = U8(b, 73);

        cu.MakeIndex = I32(b, 76);
        cu.Dura = U16(b, 80);
        cu.DuraMax = U16(b, 82);
        return cu;
    }

    /// <summary>
    /// <see cref="DecodeClientItem"/> 的逆操作：把 <c>TClientItem</c> 写成 84 字节。
    /// <para>
    /// 唯一用途是 `.itm` 背包存档。台湾 <c>ClFunc.pas@115-126 SaveBags</c> 写的是
    /// <c>FileWrite (fhandle, pbuf^, sizeof(TClientItem) * MAXBAGITEMCL)</c> ——
    /// 直接 dump 52 件 Delphi 记录的内存块（<c>MAXBAGITEMCL = 52</c>，见 ClMain.pas@38），
    /// 不是逐字段文本。所以这里每个字段的偏移必须与 <see cref="DecodeClientItem"/> 一字不差，
    /// 否则 <c>Loadbags</c> 读回来会整体错格。
    /// </para>
    /// <para>
    /// 姓名按 GBK(936) 写：与 <c>Ansi.GetStringData</c>（读物品名走的本机数据文件口径）对称。
    /// 超容量按**字节**截到 14（Delphi <c>string[14]</c> 的单位是字节），不按字符数，否则中文名会写出界。
    /// </para>
    /// </summary>
    public static byte[] EncodeClientItem(ClientItem cu)
    {
        byte[] b = new byte[CLIENT_ITEM_SIZE];
        if (cu == null) return b;
        StdItem s = cu.S;

        // Name：Delphi ShortString[14] = 长度字节(0) + 最多 14 字节(1..14)，15 起才是下一个字段
        byte[] nm = Ansi.GetBytes(s.Name ?? "");
        int nlen = nm.Length > 14 ? 14 : nm.Length;
        b[0] = (byte)nlen;
        for (int i = 0; i < nlen; i++) b[1 + i] = nm[i];

        b[15] = (byte)s.StdMode;
        b[16] = (byte)s.Shape;
        b[17] = (byte)s.Weight;
        b[18] = (byte)s.AniCount;
        b[19] = (byte)(sbyte)s.SpecialPwr;      // shortint：-1..-100 原样写，读回 (sbyte) 复原
        b[20] = (byte)s.ItemDesc;
        W16(b, 22, s.Looks);
        W16(b, 24, s.DuraMax);
        W16(b, 26, s.AC);
        W16(b, 28, s.MAC);
        W16(b, 30, s.DC);
        W16(b, 32, s.MC);
        W16(b, 34, s.SC);
        b[36] = (byte)s.Need;
        b[37] = (byte)s.NeedLevel;
        W32(b, 40, s.Price);
        W32(b, 44, s.Stock);
        b[48] = (byte)s.AtkSpd;
        b[49] = (byte)s.Agility;
        b[50] = (byte)s.Accurate;
        b[51] = (byte)s.MgAvoid;
        b[52] = (byte)s.Strong;
        b[53] = (byte)s.Undead;
        W32(b, 56, s.HpAdd);
        W32(b, 60, s.MpAdd);
        W32(b, 64, s.ExpAdd);
        b[68] = (byte)s.EffType1;
        b[69] = (byte)s.EffRate1;
        b[70] = (byte)s.EffValue1;
        b[71] = (byte)s.EffType2;
        b[72] = (byte)s.EffRate2;
        b[73] = (byte)s.EffValue2;

        W32(b, 76, cu.MakeIndex);
        W16(b, 80, cu.Dura);
        W16(b, 82, cu.DuraMax);
        return b;
    }

    private static void W16(byte[] b, int o, int v)
    {
        b[o] = (byte)(v & 0xFF);
        b[o + 1] = (byte)((v >> 8) & 0xFF);
    }

    private static void W32(byte[] b, int o, int v)
    {
        b[o] = (byte)(v & 0xFF);
        b[o + 1] = (byte)((v >> 8) & 0xFF);
        b[o + 2] = (byte)((v >> 16) & 0xFF);
        b[o + 3] = (byte)((v >> 24) & 0xFF);
    }

    /// <summary>TCharDesc：Feature + Status 两个 integer。</summary>
    public static void DecodeCharDesc(byte[] b, out int feature, out int status)
    {
        feature = b.Length >= 4 ? I32(b, 0) : 0;
        status = b.Length >= 8 ? I32(b, 4) : 0;
    }

    /// <summary>TMessageBodyW：Param1/Param2/Tag1/Tag2 四个 word。</summary>
    public static void DecodeBodyW(byte[] b, out int p1, out int p2, out int t1, out int t2)
    {
        p1 = b.Length >= 2 ? U16(b, 0) : 0;
        p2 = b.Length >= 4 ? U16(b, 2) : 0;
        t1 = b.Length >= 6 ? U16(b, 4) : 0;
        t2 = b.Length >= 8 ? U16(b, 6) : 0;
    }

    /// <summary>TMessageBodyWL：lParam1/lParam2/lTag1/lTag2 四个 longint。</summary>
    public static void DecodeBodyWL(byte[] b, out int p1, out int p2, out int t1, out int t2)
    {
        p1 = b.Length >= 4 ? I32(b, 0) : 0;
        p2 = b.Length >= 8 ? I32(b, 4) : 0;
        t1 = b.Length >= 12 ? I32(b, 8) : 0;
        t2 = b.Length >= 16 ? I32(b, 12) : 0;
    }
}

/// <summary>台湾 Actor.pas@1362-1468 TActor.Shift 的完整移植。
/// 语义：动作开始的瞬间 XX/YY 已经是终点格（ReadyAction@1178-1182 `XX := msg.x; YY := msg.y`），
/// Move() 每帧调一次 Shift(dir, movestep, curstep, maxstep)，用（终点格, dir, step, cur, max）
/// 反推出「渲染基准格 (rx,ry)」和「像素偏移 (sx,sy)」；两者相加就走了从起点格到终点格的插值。
/// 渲染坐标 = rx*UNITX + sx, ry*UNITY + sy。
/// 斜向的 v 补偿（max>=6 时 v=1/2）是原版为让斜向看起来自然的整套回退量，必须照抄，否则斜走会歪。</summary>
public static class ActorShift
{
    /// <summary>台湾 UNITX / UNITY</summary>
    public const int UNITX = 48;
    public const int UNITY = 32;

    // 台湾 DR_ 方向常量与 Mir 方向一致：0 上 / 1 右上 / 2 右 / 3 右下 / 4 下 / 5 左下 / 6 左 / 7 左上

    public static void Compute(int dir, int step, int cur, int max, int xx, int yy,
                               out int rx, out int ry, out int sx, out int sy)
    {
        int unx = UNITX * step;
        int uny = UNITY * step;
        if (max < 1) max = 1;
        if (cur < 0) cur = 0;
        if (cur > max) cur = max;
        rx = xx; ry = yy; sx = 0; sy = 0;
        int ss, v;
        ss = R((max - cur - 1) / (double)max) * step;
        switch (dir & 7)
        {
            case 0:  // DR_UP
                ss = R((max - cur) / (double)max) * step;
                sx = 0;
                ry = yy + ss;
                if (ss == step) sy = -R(uny / (double)max * cur);
                else            sy =  R(uny / (double)max * (max - cur));
                break;
            case 1:  // DR_UPRIGHT
                v = max >= 6 ? 2 : 0;
                ss = R((max - cur + v) / (double)max) * step;
                rx = xx - ss;
                ry = yy + ss;
                if (ss == step) { sx =  R(unx / (double)max * cur); sy = -R(uny / (double)max * cur); }
                else            { sx = -R(unx / (double)max * (max - cur)); sy =  R(uny / (double)max * (max - cur)); }
                break;
            case 2:  // DR_RIGHT
                ss = R((max - cur) / (double)max) * step;
                rx = xx - ss;
                if (ss == step) sx =  R(unx / (double)max * cur);
                else            sx = -R(unx / (double)max * (max - cur));
                sy = 0;
                break;
            case 3:  // DR_DOWNRIGHT
                v = max >= 6 ? 2 : 0;
                ss = R((max - cur - v) / (double)max) * step;
                rx = xx - ss;
                ry = yy - ss;
                if (ss == step) { sx =  R(unx / (double)max * cur); sy =  R(uny / (double)max * cur); }
                else            { sx = -R(unx / (double)max * (max - cur)); sy = -R(uny / (double)max * (max - cur)); }
                break;
            case 4:  // DR_DOWN
                v = max >= 6 ? 1 : 0;
                ss = R((max - cur - v) / (double)max) * step;
                sx = 0;
                ry = yy - ss;
                if (ss == step) sy =  R(uny / (double)max * cur);
                else            sy = -R(uny / (double)max * (max - cur));
                break;
            case 5:  // DR_DOWNLEFT
                v = max >= 6 ? 2 : 0;
                ss = R((max - cur - v) / (double)max) * step;
                rx = xx + ss;
                ry = yy - ss;
                if (ss == step) { sx = -R(unx / (double)max * cur); sy =  R(uny / (double)max * cur); }
                else            { sx =  R(unx / (double)max * (max - cur)); sy = -R(uny / (double)max * (max - cur)); }
                break;
            case 6:  // DR_LEFT
                ss = R((max - cur) / (double)max) * step;
                rx = xx + ss;
                if (ss == step) sx = -R(unx / (double)max * cur);
                else            sx =  R(unx / (double)max * (max - cur));
                sy = 0;
                break;
            default: // 7 DR_UPLEFT
                v = max >= 6 ? 2 : 0;
                ss = R((max - cur + v) / (double)max) * step;
                rx = xx + ss;
                ry = yy + ss;
                if (ss == step) { sx = -R(unx / (double)max * cur); sy = -R(uny / (double)max * cur); }
                else            { sx =  R(unx / (double)max * (max - cur)); sy =  R(uny / (double)max * (max - cur)); }
                break;
        }
    }

    /// <summary>Delphi 的 Round 是银行家舍入（Round(x.5) 取偶），与 Math.Round 默认的 ToEven 一致。</summary>
    private static int R(double v) => (int)Math.Round(v, MidpointRounding.ToEven);
}
