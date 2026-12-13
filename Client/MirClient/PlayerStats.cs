using System;

namespace MirClient;

/// <summary>
/// 角色属性（台湾 PTClientActor 的 Abil 显示子集，供状态窗 DStateWinDirectPaint @2533 使用）。
/// 台湾数据来自服务器 SM_ABILITY / SM_SUBABILITY → 本地协议层未接入前先用 1 级新手演示值。
/// 注意：台湾 TAbility 里 AC/MAC/DC/MC/SC 是 word（Lobyte=下限、Hibyte=上限），这里拆成两个 int。
/// </summary>
public sealed class PlayerStats
{
    public string Name = "";      // 台湾 Myself.Name 初始为空（Myself 由 SM_LOGON 时才新建），真实名来自 SM_USERNAME
    public int Level = 1;

    // 台湾 Abil.AC/MAC/DC/MC/SC：word，低字节-高字节（@2601-2605）
    public int AcLow, AcHigh;
    public int MacLow, MacHigh;
    public int DcLow = 1, DcHigh = 2;
    public int McLow, McHigh;
    public int ScLow, ScHigh;

    public int Hp = 5, MaxHp = 5;
    // 台湾 Abil.MP 由服务器 SM_ABILITY 下发；本地演示值给足（施法 MP 检查 ClMain.pas @2061 需要 > Spell+DefSpell）
    public int Mp = 500, MaxMp = 500;

    // 详细属性页（@2625-2666）
    public double Exp, MaxExp = 100;
    public int Weight, MaxWeight = 30;
    public int WearWeight, MaxWearWeight = 15;
    public int HandWeight, MaxHandWeight = 15;
    public int HitPoint = 1;      // 准确度（MyHitPoint）
    public int SpeedPoint = 1;    // 敏捷度（MySpeedPoint）
    /// <summary>台湾 TActor.HitSpeed（Actor.pas@464 `shortint`，攻速偏移：(-)减速 (+)加速），
    /// CanNextHit@3565 里按 `HitSpeed * 60` 抵扣攻速间隔。非 EI 版 TAbility 不带该字节，默认 0。</summary>
    public int HitSpeed;
    public int AntiMagic;         // 魔法防御（×10 显示 %）
    public int AntiPoison;        // 中毒防御
    public int PoisonRecover;     // 中毒恢复
    public int HealthRecover;     // 体力恢复
    public int SpellRecover;      // 魔法恢复

    // 立绘（@2563-2564）：头发帧 440 + Hair div 2（女 480 + Hair div 2）
    // 注意 Prguse 里 440/450/460/470/480 都是 1×1 空帧，Hair=0/2 才有实体发型（441=24×16@83,1）
    public int Hair = 2;
    public int Sex; // 0 男 / 1 女

    /// <summary>台湾 Myself.Feature（SM_FEATURECHANGED / SM_TAKEON_OK 下发的外形位打包）。</summary>
    public int Feature;

    // 背包金币（DItemBagDirectPaint @3936）：真实值只来自 SM_GOLDCHANGED(653)，
    // 本地不给演示初值，否则未连服务器也会显示有钱。
    public int Gold;

    // ---- 物品提示（FState.pas GetMouseItemInfo @3606）与状态窗名字所需 ----
    public int Job;                 // Myself.Job：0 武士 / 1 魔法师 / 2 道士（技能书 StdMode=4 判定）
    public string UserName = "";    // Myself.UserName（状态窗 @2765；空则回退 Name）
    public string DescUserName = ""; // Myself.DescUserName（DrawScrn.pas @312/@320 名字 = DescUserName + '\' + UserName）
    public int NameColor = 0xFFFFFF;// Myself.NameColor（clWhite）
    public string GuildName = "";   // @2769 GuildName + ' ' + GuildRankName
    public string GuildRankName = "";
}
