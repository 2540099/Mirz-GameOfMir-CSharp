using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 的 TUserHuman 小方法：区域人数、6/28 补丁修复、技能等级、连接日志。
    /// </summary>
    public partial class TUserHuman
    {
        // Initialize 的 Big5 提示串（ObjBase.pas 8713-8771）
        private static readonly string MSG_VER_ERROR = Globals.Zh("程式版本错误");        // 程式版本錯誤
        private static readonly string MSG_DISCONNECT = Globals.Zh("中断连线");                                     // 中斷連線
        private static readonly string MSG_ATTACK_FREE = Globals.Zh("[攻击模式：自由攻击模式]");
        private static readonly string MSG_ATTACK_PEACE = Globals.Zh("[攻击模式：和平攻击模式]");
        private static readonly string MSG_ATTACK_GROUP = Globals.Zh("[攻击模式：组队攻击模式]");
        private static readonly string MSG_ATTACK_GUILD = Globals.Zh("[攻击模式：公会攻击模式]");
        private static readonly string MSG_ATTACK_PK = Globals.Zh("[攻击模式：善恶对决模式]");
        private static readonly string MSG_ATTACK_HINT = Globals.Zh("变更攻击模式： CTRL-H ");
        private static readonly string MSG_WELCOME_TEST = Globals.Zh("欢迎来到传奇正式伺服器，请上官网www.mir2.com.tw了解更多游戏规则。");
        private static readonly string MSG_USER_LIMIT = Globals.Zh("伺服器人数已达上限。");
        private static readonly string MSG_TRIAL_MODE = Globals.Zh("现在在体验模式中，可免费体验至七级为止，但有部分受限制。");
        private static readonly string MSG_VER_URL = Globals.Zh("连线中断，请至本游戏网站参阅收费相关讯息。http://www.mir2.com.tw) ");
        private static readonly string MSG_TRIAL_LEVEL =Globals.Zh("体验模式可使用到第七级。");
        private static readonly string MSG_FREE_PERIOD = Globals.Zh("现在是免费试玩期间。");
        private static readonly string MSG_WELCOME_VENTURE = Globals.Zh("欢迎来到冒险伺服器。");

        /// <summary>
        /// Initialize（8524）：玩家进图后的完整初始化。
        /// 【事实】
        ///   - 先做测试服等级/金币补足、清掉名字为空的物品、卸下不合规装备；
        ///   - `TAIWANEVENTITEM` 在**转服前**直接丢弃，转服后则转成活动状态（蓝字 60000 秒）；
        ///   - 最后按序发 `RM_LOGON` → 随机传送判定 → `RM_ABILITY/SUBABILITY/DAYCHANGING/
        ///     SENDUSEITEMS/SENDMYMAGIC` → 公会 → 长击技能 → 断线回城 → 奴隶恢复 → 初始任务。
        /// </summary>
        public override void Initialize()
        {
            if (Globals.BoTestServer)
            {
                if (Abil.Level < Globals.TestLevel) Abil.Level = (byte)Globals.TestLevel;
                if (Gold < Globals.TestGold) Gold = Globals.TestGold;
            }
            if (Globals.BoTestServer || Globals.BoServiceMode)
                ApprovalMode = 3;

            MapMoveTime = GetTickCount();
            LoginDateTime = DateTime.Now.ToOADate();
            LoginTime = GetTickCount();

            base.Initialize();

            // 物品表里没有的（名字为空）直接删
            for (int i = ItemList.Count - 1; i >= 0; i--)
            {
                if (Globals.GetStdItemName(((TUserItemRef)ItemList[i]).Value.Index) == "")
                {
                    ItemList.Delete(i);
                }
            }

            // 状态计时
            for (int i = 0; i <= 11; i++)
            {
                if (StatusArr[i] > 0)
                    StatusTimes[i] = GetTickCount();
            }
            CharStatus = GetCharStatus();

            // 卸下不合规装备
            for (int i = 0; i <= 12; i++)
            {
                if (UseItems[i].Value.Index > 0)
                {
                    var ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                    if (ps != null)
                    {
                        if (!Globals.IsTakeOnAvailable(i, ps.Value))
                        {
                            AddItem(new TUserItemRef { Value = UseItems[i].Value });
                            UseItems[i].Value.Index = 0;
                        }
                    }
                    else
                        UseItems[i].Value.Index = 0;
                }
            }

            // 活动物品
            for (int i = 0; i < ItemList.Count; i++)
            {
                var pu = (TUserItemRef)ItemList[i];
                var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                if (ps != null && ps.Value.StdMode == TAIWANEVENTITEM)
                {
                    if (!BoServerShifted)
                    {
                        ItemList.Delete(i);
                        i--;
                        continue;
                    }
                    else
                    {
                        TaiwanEventItemName = ps.Value.Name.Value;
                        BoTaiwanEventUser = true;
                        StatusArr[STATE_BLUECHAR] = 60000;
                        Light = GetMyLight();
                        SendRefMsg(RM_CHANGELIGHT, 0, 0, 0, 0, "");
                        CharStatus = GetCharStatus();
                    }
                }
            }

            // 去掉重复 MakeIndex（同一物品名 + 同一流水号）
            for (int i = ItemList.Count - 1; i >= 0; i--)
            {
                var pu = (TUserItemRef)ItemList[i];
                string iname = Globals.GetStdItemName(pu.Value.Index);
                int sidx = pu.Value.MakeIndex;
                for (int k = i - 1; k >= 0; k--)
                {
                    var pk = (TUserItemRef)ItemList[k];
                    if (iname == Globals.GetStdItemName(pk.Value.Index) && sidx == pk.Value.MakeIndex)
                    {
                        ItemList.Delete(k);
                        break;
                    }
                }
            }

            SendMsg(this, RM_LOGON, 0, 0, 0, 0, "");

            if (Abil.Level <= EXPERIANCELEVEL && GetUserMassCount() >= 80)
                RandomSpaceMove(PEnvir.MapName, 0);
            if (MustRandomMove)
                RandomSpaceMove(PEnvir.MapName, 0);

            UserDegree = (byte)Globals.GetMyDegree(UserName.Value);
            CheckHomePos();

            for (int i = 0; i < MagicList.Count; i++)
                CheckMagicSpecialAbility((TUserMagic)MagicList[i]);

            // 新角色赠送
            if (FirstTimeConnection)
            {
                void GiveIfAny(string iname)
                {
                    var pi = new TUserItemRef();
                    if (Globals.CopyToUserItemFromName != null &&
                        Globals.CopyToUserItemFromName(iname, ref pi.Value))
                        ItemList.Add(pi);
                }
                GiveIfAny(Globals.__Candle);
                GiveIfAny(Globals.__BasicDrug);
                GiveIfAny(Globals.__WoodenSword);
                GiveIfAny(Sex == 0 ? Globals.__ClothsForMan : Globals.__ClothsForWoman);
            }

            RecalcLevelAbilitys();
            RecalcAbilitys();
            Abil.MaxExp = (uint)GetNextLevelExp(Abil.Level);
            WAbil.MaxExp = Abil.MaxExp;

            if (FreeGulityCount == 0)
            {
                PlayerKillingPoint = 0;
                FreeGulityCount++;
            }

            if (Gold > BAGGOLD * 2) Gold = BAGGOLD * 2;

            if (!BoServerShifted)
            {
                if (ClientVersion < VERSION_NUMBER ||
                    ClientVersion != LoginClientVersion ||
                    (ClientCheckSum != Globals.ClientCheckSumValue1 &&
                     ClientCheckSum != Globals.ClientCheckSumValue2 &&
                     ClientCheckSum != Globals.ClientCheckSumValue3))
                {
                    SysMsg(MSG_VER_ERROR, 0);
                    if (Forms.TFrmDB.TAIWANVERSION)
                        SysMsg("(http://www.mir2.com.tw)", 0);
                    SysMsg(MSG_DISCONNECT, 0);
                    EmergencyClose = true;
                    return;
                }

                switch (HumAttackMode)
                {
                    case HAM_ALL: SysMsg(MSG_ATTACK_FREE, 1); break;
                    case HAM_PEACE: SysMsg(MSG_ATTACK_PEACE, 1); break;
                    case HAM_GROUP: SysMsg(MSG_ATTACK_GROUP, 1); break;
                    case HAM_GUILD: SysMsg(MSG_ATTACK_GUILD, 1); break;
                    case HAM_PKATTACK: SysMsg(MSG_ATTACK_PK, 1); break;
                }
                SysMsg(MSG_ATTACK_HINT, 1);

                if (Globals.BoTestServer)
                {
                    SysMsg(MSG_WELCOME_TEST, 1);
                    if (Globals.GetUserCount() > Globals.TestServerMaxUser)
                    {
                        if (UserDegree < UD_OBSERVER)
                        {
                            SysMsg(MSG_USER_LIMIT, 0);
                            SysMsg(MSG_DISCONNECT, 0);
                            EmergencyClose = true;
                        }
                    }
                }

                if (ApprovalMode == 1)
                {
                    if (!BoServerShifted)
                        SysMsg(MSG_TRIAL_MODE, 1);
                    AvailableGold = 100000;
                    if (Abil.Level > EXPERIANCELEVEL)
                    {
                        SysMsg(MSG_TRIAL_LEVEL, 0);
                        SysMsg(MSG_VER_URL, 0);
                        EmergencyClose = true;
                    }
                }
                if (ApprovalMode > 3)
                {
                    if (!BoServerShifted)
                        SysMsg(MSG_FREE_PERIOD, 1);
                }
                if (Globals.BoVentureServer)
                    SysMsg(MSG_WELCOME_VENTURE, 1);
            }

            Bright = Globals.MirDayTime;
            SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
            SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
            SendMsg(this, RM_DAYCHANGING, 0, 0, 0, 0, "");
            SendMsg(this, RM_SENDUSEITEMS, 0, 0, 0, 0, "");
            SendMsg(this, RM_SENDMYMAGIC, 0, 0, 0, 0, "");

            MyGuild = Globals.GetGuildFromMemberName(UserName.Value);
            if (MyGuild != null)
                Globals.GuildMemberLogin(this, MyGuild);

            if (PLongHitSkill != null && !BoAllowLongHit)
            {
                BoAllowLongHit = true;
                SendSocket(null, "+LNG");
            }

            if (PEnvir.NoReconnect)
                RandomSpaceMove(PEnvir.BackMap, 0);

            if (PrevServerSlaves.Count > 0)
            {
                for (int i = 0; i < PrevServerSlaves.Count; i++)
                    RmMakeSlaveProc((TSlaveInfo)PrevServerSlaves[i]);
                PrevServerSlaves.Clear();
            }

            if (!BoServerShifted)
                SendMsg(this, RM_DOSTARTUPQUEST, 0, 0, 0, 0, "");
        }

        /// <summary>GetUserMassCount（8465）：周围 10 格内的人数。</summary>
        public virtual int GetUserMassCount()
            => Globals.GetAreaUserCount(PEnvir, CX, CY, 10);

        /// <summary>
        /// Reset_6_28_bugitems（8493）：修复 `DuraMax = 0` 的物品。
        /// 【事实】三处循环的判据各不相同：装备栏与背包看 `DuraMax = 0`，
        /// 保存物品（仓库）看 **`Index &gt;= 164`**。
        /// </summary>
        public virtual void Reset_6_28_bugitems()
        {
            for (int i = 0; i <= 12; i++)      // 8 -> 12
            {
                if (UseItems[i].Value.DuraMax == 0)
                {
                    var ps = Globals.GetStdItem?.Invoke(UseItems[i].Value.Index);
                    if (ps != null)
                        UseItems[i].Value.DuraMax = ps.Value.DuraMax;
                }
            }
            for (int i = ItemList.Count - 1; i >= 0; i--)
            {
                var pu = (TUserItemRef)ItemList[i];
                if (pu.Value.DuraMax == 0)
                {
                    var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (ps != null)
                    {
                        var v = pu.Value;
                        v.DuraMax = ps.Value.DuraMax;
                        pu.Value = v;
                    }
                }
            }
            for (int i = SaveItems.Count - 1; i >= 0; i--)
            {
                var pu = (TUserItemRef)SaveItems[i];
                if (pu.Value.Index >= 164)
                {
                    var ps = Globals.GetStdItem?.Invoke(pu.Value.Index);
                    if (ps != null)
                    {
                        var v = pu.Value;
                        v.DuraMax = ps.Value.DuraMax;
                        pu.Value = v;
                    }
                }
            }
        }

        // ChangeSkillLevel 的 Big5 提示（ObjBase.pas 9573）
        private static readonly string MSG_SKILL_LEVEL = Globals.Zh("修炼等级"); // 修煉等級
        private static readonly string MSG_SKILL_CHANGED = Globals.Zh("变更为");               // 變更為

        /// <summary>
        /// ChangeSkillLevel（9560）：把指定名字的魔法等级改成 lv（上限 3）。
        /// 【事实】遍历**所有**同名魔法条目（不 break），逐个发 `RM_MAGIC_LVEXP` 并提示。
        /// </summary>
        public virtual void ChangeSkillLevel(string magname, byte lv)
        {
            lv = (byte)_MIN(3, lv);
            for (int i = MagicList.Count - 1; i >= 0; i--)
            {
                var um = (TUserMagic)MagicList[i];
                if (DelphiString.CompareText(um.pDef.Value.MagicName.Value, magname) == 0)
                {
                    um.Level = lv;
                    SendMsg(this, RM_MAGIC_LVEXP, 0,
                        um.pDef.Value.MagicId, um.Level, um.CurTrain, "");
                    SysMsg(magname + MSG_SKILL_LEVEL + DelphiString.IntToStr(lv) + MSG_SKILL_CHANGED, 1);
                }
            }
        }

        /// <summary>CmdMakeFullSkill（9578）：直接转调 ChangeSkillLevel。</summary>
        public virtual void CmdMakeFullSkill(string magname, byte lv)
        {
            ChangeSkillLevel(magname, lv);
        }

        /// <summary>
        /// WriteConLog（8861）：写连接日志。
        /// 【事实】只有 `ApprovalMode = 2` 或测试服才统计在线秒数，否则计 0；
        /// `AvailableMode = 2` 且等级 ≤ EXPERIANCELEVEL 时类型记为 5。
        /// </summary>
        public virtual void WriteConLog()
        {
            uint contime;
            if (ApprovalMode == 2 || Globals.BoTestServer)
                contime = (GetTickCount() - LoginTime) / 1000;
            else
                contime = 0;

            int contype = AvailableMode;
            if (AvailableMode == 2 && Abil.Level <= EXPERIANCELEVEL)
                contype = 5;

            Globals.AddConLog(UserAddress + "\t" +
                              UserId.Value + "\t" +
                              UserName.Value + "\t" +
                              DelphiString.IntToStr((int)contime) + "\t" +
                              LoginDateTime.ToString("yyyy-MM-dd HH:mm:ss") + "\t" +
                              DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" +
                              DelphiString.IntToStr(contype));

            if (AvailableMode == 2 && Abil.Level > EXPERIANCELEVEL)
                Globals.SendGameTimeOfTimeCardUser(UserId.Value, (int)(contime / 60));
        }
    }
}
