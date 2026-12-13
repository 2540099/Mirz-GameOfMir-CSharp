using System;
using System.IO;
using System.Text;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 403-438：单元级文本文件读写。
    /// 【事实】原文用 {$I-} 关掉 I/O 检查，出错不抛；这里用 try/catch 吞掉等价异常。
    /// 文本按 Latin-1（1 字节 ↔ 1 字符）读写，保持 AnsiString 字节语义。
    /// </summary>
    public static class ObjNpcFuncs
    {
        /// <summary>ReadStrings（403）：清空并逐行读入。</summary>
        public static void ReadStrings(string flname, TStringList strlist)
        {
            strlist.Clear();
            try
            {
                using (var sr = new StreamReader(Compat.Ansi.RealPath(flname), Encoding.Latin1))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                        strlist.Add(line);
                }
            }
            catch
            {
                // 原文 {$I-}：忽略 I/O 错误
            }
        }

        /// <summary>WriteStrings（422）：逐行重写文件（CRLF）。</summary>
        public static void WriteStrings(string flname, TStringList strlist)
        {
            try
            {
                using (var sw = new StreamWriter(Compat.Ansi.RealPath(flname), false, Encoding.Latin1))
                {
                    sw.NewLine = "\r\n";
                    for (int i = 0; i < strlist.Count; i++)
                        sw.WriteLine(strlist[i]);
                }
            }
            catch
            {
                // 原文 {$I-}：忽略 I/O 错误
            }
        }
    }

    /// <summary>
    /// NpcSayTitle 及其嵌套过程（ObjNpc.pas 440-1636）。
    /// 分块移植：本文件先落「文件名单助手 + 任务条件 + 装备栏查物」。
    /// </summary>
    public partial class TNormNpc
    {
        // ==================================================================
        // 文件名表助手（ObjNpc.pas 449-575）
        // 原文里这些函数把 EnvirDir + listfile 拼路径，逐行比对用户名。
        // ==================================================================

        /// <summary>CheckNameAndDeleteFromFileList（449）。</summary>
        public bool CheckNameAndDeleteFromFileList(string uname, string listfile)
        {
            bool result = false;
            listfile = Globals.EnvirDir + listfile;
            if (File.Exists(Compat.Ansi.RealPath(listfile)))
            {
                var strlist = new TStringList();
                ObjNpcFuncs.ReadStrings(listfile, strlist);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == uname)
                    {
                        strlist.Delete(i);
                        result = true;
                        break;
                    }
                }
                ObjNpcFuncs.WriteStrings(listfile, strlist);
            }
            else
                Globals.MainOutMessage("file not found => " + listfile);
            return result;
        }

        /// <summary>CheckNameFromFileList（482）。</summary>
        public bool CheckNameFromFileList(string uname, string listfile)
        {
            bool result = false;
            listfile = Globals.EnvirDir + listfile;
            if (File.Exists(Compat.Ansi.RealPath(listfile)))
            {
                var strlist = new TStringList();
                ObjNpcFuncs.ReadStrings(listfile, strlist);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == uname)
                    {
                        result = true;
                        break;
                    }
                }
            }
            else
                Globals.MainOutMessage("file not found => " + listfile);
            return result;
        }

        /// <summary>
        /// AddNameFromFileList（509）。
        /// 【事实】原文里的"已存在就不加"那段被整段注释掉了，这里**无条件追加**。
        /// </summary>
        public void AddNameFromFileList(string uname, string listfile)
        {
            listfile = Globals.EnvirDir + listfile;
            var strlist = new TStringList();
            if (File.Exists(Compat.Ansi.RealPath(listfile)))
                ObjNpcFuncs.ReadStrings(listfile, strlist);

            strlist.Add(uname);

            ObjNpcFuncs.WriteStrings(listfile, strlist);
        }

        /// <summary>DeleteNameFromFileList（546）：只删第一个匹配项。</summary>
        public void DeleteNameFromFileList(string uname, string listfile)
        {
            listfile = Globals.EnvirDir + listfile;
            if (File.Exists(Compat.Ansi.RealPath(listfile)))
            {
                var strlist = new TStringList();
                ObjNpcFuncs.ReadStrings(listfile, strlist);
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str == uname)
                    {
                        strlist.Delete(i);
                        break;
                    }
                }
                ObjNpcFuncs.WriteStrings(listfile, strlist);
            }
            else
                Globals.MainOutMessage("file not found => " + listfile);
        }

        // ==================================================================
        // GetPP（305）：解析 P0..P9 / G0..G9 / D0..D9
        // ==================================================================

        /// <summary>
        /// GetPP（305）：把 "P3" → 3、"G3" → 103、"D3" → 203；其余返回 -1。
        /// 【事实】只认**长度恰好 2** 的字符串，首字母大小写不敏感。
        /// </summary>
        public static int GetPP(string str)
        {
            int result = -1;
            if (str != null && str.Length == 2)
            {
                char c = char.ToUpperInvariant(str[0]);
                int n = Str_ToInt(str[1].ToString(), -1);
                if (c == 'P')
                {
                    if (n >= 0 && n <= 9) result = n;
                }
                if (c == 'G')
                {
                    if (n >= 0 && n <= 9) result = 100 + n;
                }
                if (c == 'D')
                {
                    if (n >= 0 && n <= 9) result = 200 + n;
                }
            }
            return result;
        }

        // ==================================================================
        // CheckQuestCondition（576）
        // ==================================================================

        /// <summary>
        /// 【事实】`BoRequire` 为真时逐条检查 MAXREQUIRE(10) 项：
        ///   RandomCount > 0 → `Random(RandomCount) <> 0` 即失败；
        ///   再比对 `who.GetQuestMark(CheckIndex) <> CheckValue`。
        /// 任一失败立即返回 FALSE。
        /// </summary>
        public bool CheckQuestCondition(TQuestRecord pq, TCreature who)
        {
            bool result = true;
            if (pq.BoRequire)
            {
                for (int i = 0; i < TQuestRecord.MAXREQUIRE; i++)
                {
                    if (pq.QuestRequireArr[i].RandomCount > 0)
                    {
                        if (Random(pq.QuestRequireArr[i].RandomCount) != 0)
                        {
                            result = false;
                            break;
                        }
                    }
                    if (who.GetQuestMark(pq.QuestRequireArr[i].CheckIndex) != pq.QuestRequireArr[i].CheckValue)
                    {
                        result = false;
                        break;
                    }
                }
            }
            return result;
        }

        // ==================================================================
        // FindItemFromState（596）
        // ==================================================================

        /// <summary>
        /// 按名字找玩家**身上**的物品（找不到返回 null）。
        /// 【事实】
        ///   - `[NECKLACE]/[RING]/[ARMRING]/[WEAPON]/[HELMET]/[BUJUK]/[BELT]/[BOOTS]/[CHARM]`
        ///     走 UseItems 固定槽位；[RING] / [ARMRING] 先查左再查右（右覆盖左）；
        ///   - 其它名字走 `who.FindItemWear`，返回的 `n`（匹配数量）&lt; count 时判为 nil；
        ///   - 原文对这两条规则一致，注意 `count` 是"至少要几个"，不是"要几个"。
        /// </summary>
        public TUserItemRef FindItemFromState(string iname, int count, TCreature who)
        {
            if (CompareLStr(iname, "[NECKLACE]", 4))
            {
                if (who.UseItems[U_NECKLACE].Value.Index > 0)
                    return who.UseItems[U_NECKLACE];
                return null;
            }
            if (CompareLStr(iname, "[RING]", 4))
            {
                TUserItemRef r = null;
                if (who.UseItems[U_RINGL].Value.Index > 0)
                    r = who.UseItems[U_RINGL];
                if (who.UseItems[U_RINGR].Value.Index > 0)
                    r = who.UseItems[U_RINGR];
                return r;
            }
            if (CompareLStr(iname, "[ARMRING]", 4))
            {
                TUserItemRef r = null;
                if (who.UseItems[U_ARMRINGL].Value.Index > 0)
                    r = who.UseItems[U_ARMRINGL];
                if (who.UseItems[U_ARMRINGR].Value.Index > 0)
                    r = who.UseItems[U_ARMRINGR];
                return r;
            }
            if (CompareLStr(iname, "[WEAPON]", 4))
            {
                if (who.UseItems[U_WEAPON].Value.Index > 0)
                    return who.UseItems[U_WEAPON];
                return null;
            }
            if (CompareLStr(iname, "[HELMET]", 4))
            {
                if (who.UseItems[U_HELMET].Value.Index > 0)
                    return who.UseItems[U_HELMET];
                return null;
            }
            // 2003/03/15 COPARK 物品栏扩充
            if (CompareLStr(iname, "[BUJUK]", 4))
            {
                if (who.UseItems[U_BUJUK].Value.Index > 0)
                    return who.UseItems[U_BUJUK];
                return null;
            }
            if (CompareLStr(iname, "[BELT]", 4))
            {
                if (who.UseItems[U_BELT].Value.Index > 0)
                    return who.UseItems[U_BELT];
                return null;
            }
            if (CompareLStr(iname, "[BOOTS]", 4))
            {
                if (who.UseItems[U_BOOTS].Value.Index > 0)
                    return who.UseItems[U_BOOTS];
                return null;
            }
            if (CompareLStr(iname, "[CHARM]", 4))
            {
                if (who.UseItems[U_CHARM].Value.Index > 0)
                    return who.UseItems[U_CHARM];
                return null;
            }

            int n = 0;
            var found = who.FindItemWear(iname, ref n);
            if (n < count)
                found = null;
            return found;
        }

        // ==================================================================
        // CheckSayingCondition（656-949）：QI_* 条件全集
        // ==================================================================

        /// <summary>
        /// NpcSayTitle 的外层局部变量 latesttakeitem（被 QI_ISTAKEITEM 读取，
        /// 由 TakeItemFromUser 写入）。原文是函数局部变量，这里提升为实例字段；
        /// NPC 交互在单线程消息循环里串行执行，语义等价。
        /// </summary>
        public string LatestTakeItem = "";

        // NpcSayTitle 的其它外层局部变量（原文是函数局部，这里提升为实例字段；
        // NPC 交互在单线程消息循环里串行执行，语义等价）。
        /// <summary>bosaynow：动作里要求"立即说话/刷新"。</summary>
        public bool BoSayNow;
        /// <summary>pcheckitem：QI_CHECKITEM / QI_CHECKDURA* 命中的物品，供 QA_TAKECHECKITEM 使用。</summary>
        public TUserItemRef PCheckItem;
        /// <summary>batchlist / batchdelay / previousbatchdelay：QA_BATCH* 的延迟移动队列。</summary>
        public TStringList BatchList = new TStringList();
        public int BatchDelay;
        public int PreviousBatchDelay;

        /// <summary>
        /// CheckSayingCondition（656）：任一条件不满足立即置 FALSE（不提前 break，继续跑完整表）。
        /// 【事实】注意几个原文特征：
        ///   - `QI_RANDOM` 用 `Random(IfParamVal)`，没有 `&gt;0` 保护（IfParamVal=0 时 Delphi 返回 0）；
        ///   - `QI_CHECKBAGGAGE` 有参数时先把 Result 置 FALSE，再逐条重新判定；
        ///   - `QI_CHECKMON_AREA` 是空分支；
        ///   - `QI_TIMEHOUR/QI_TIMEMIN` 会**回写** `IfTagVal := IfParamVal`（pqc 是指针，改动会保留）。
        /// </summary>
        public bool CheckSayingCondition(TList clist, TCreature who)
        {
            bool Result = true;

            int n, param, tag, count, durasum, duratop;

            for (int i = 0; i < clist.Count; i++)
            {
                var pqc = (TQuestConditionInfo)clist[i];
                switch (pqc.IfIdent)
                {
                    case QI_CHECK:
                        {
                            param = Str_ToInt(pqc.IfParam, 0);
                            tag = Str_ToInt(pqc.IfTag, 0);
                            n = who.GetQuestMark(param);
                            if (n == 0)
                            {
                                if (tag != 0) Result = false;
                            }
                            else
                                if (tag == 0) Result = false;
                        }
                        break;
                    case QI_CHECKOPENUNIT:
                        {
                            param = Str_ToInt(pqc.IfParam, 0);
                            tag = Str_ToInt(pqc.IfTag, 0);
                            n = who.GetQuestOpenIndexMark(param);
                            if (n == 0)
                            {
                                if (tag != 0) Result = false;
                            }
                            else
                                if (tag == 0) Result = false;
                        }
                        break;
                    case QI_CHECKUNIT:
                        {
                            param = Str_ToInt(pqc.IfParam, 0);
                            tag = Str_ToInt(pqc.IfTag, 0);
                            n = who.GetQuestFinIndexMark(param);
                            if (n == 0)
                            {
                                if (tag != 0) Result = false;
                            }
                            else
                                if (tag == 0) Result = false;
                        }
                        break;
                    case QI_RANDOM:
                        if (Random(pqc.IfParamVal) != 0) Result = false;
                        break;
                    case QI_GENDER:
                        if (DelphiString.CompareText(pqc.IfParam, "MAN") == 0)
                        {
                            if (who.Sex != 0) Result = false;
                        }
                        else
                        {
                            if (who.Sex != 1) Result = false;
                        }
                        break;
                    case QI_DAYTIME:
                        if (DelphiString.CompareText(pqc.IfParam, "SUNRAISE") == 0)
                            if (Globals.MirDayTime != 0) Result = false;
                        if (DelphiString.CompareText(pqc.IfParam, "DAY") == 0)
                            if (Globals.MirDayTime != 1) Result = false;
                        if (DelphiString.CompareText(pqc.IfParam, "SUNSET") == 0)
                            if (Globals.MirDayTime != 2) Result = false;
                        if (DelphiString.CompareText(pqc.IfParam, "NIGHT") == 0)
                            if (Globals.MirDayTime != 3) Result = false;
                        break;
                    case QI_DAYOFWEEK:
                        if (CompareLStr(pqc.IfParam, "Sun", 3))
                            if (DayOfWeek(Date) != 1) Result = false;
                        if (CompareLStr(pqc.IfParam, "Mon", 3))
                            if (DayOfWeek(Date) != 2) Result = false;
                        if (CompareLStr(pqc.IfParam, "Tue", 3))
                            if (DayOfWeek(Date) != 3) Result = false;
                        if (CompareLStr(pqc.IfParam, "Wed", 3))
                            if (DayOfWeek(Date) != 4) Result = false;
                        if (CompareLStr(pqc.IfParam, "Thu", 3))
                            if (DayOfWeek(Date) != 5) Result = false;
                        if (CompareLStr(pqc.IfParam, "Fri", 3))
                            if (DayOfWeek(Date) != 6) Result = false;
                        if (CompareLStr(pqc.IfParam, "Sat", 3))
                            if (DayOfWeek(Date) != 7) Result = false;
                        break;
                    case QI_TIMEHOUR:
                        {
                            if (pqc.IfParamVal != 0 && pqc.IfTagVal == 0)
                                pqc.IfTagVal = pqc.IfParamVal;
                            DecodeTime(DelphiSys.Time, out ushort ahour, out ushort amin, out ushort asec, out ushort amsec);
                            if (!(ahour >= pqc.IfParamVal && ahour <= pqc.IfTagVal))
                                Result = false;
                        }
                        break;
                    case QI_TIMEMIN:
                        {
                            if (pqc.IfParamVal != 0 && pqc.IfTagVal == 0)
                                pqc.IfTagVal = pqc.IfParamVal;
                            DecodeTime(DelphiSys.Time, out ushort ahour, out ushort amin, out ushort asec, out ushort amsec);
                            if (!(amin >= pqc.IfParamVal && amin <= pqc.IfTagVal))
                                Result = false;
                        }
                        break;
                    case QI_CHECKITEM:
                        {
                            PCheckItem = who.FindItemNameEx(pqc.IfParam, out count, out durasum, out duratop);
                            if (count < pqc.IfTagVal)
                                Result = false;
                        }
                        break;
                    case QI_CHECKITEMW:
                        {
                            var pcheckitem = FindItemFromState(pqc.IfParam, pqc.IfTagVal, who);
                            if (pcheckitem == null)
                                Result = false;
                        }
                        break;
                    case QI_CHECKGOLD:
                        if (who.Gold < pqc.IfParamVal) Result = false;
                        break;
                    case QI_ISTAKEITEM:
                        if (LatestTakeItem != pqc.IfParam) Result = false;
                        break;
                    case QI_CHECKLEVEL:
                        if (who.Abil.Level < pqc.IfParamVal) Result = false;
                        break;
                    case QI_CHECKJOB:
                        if (CompareLStr(pqc.IfParam, "Warrior", 3))
                            if (who.Job != 0) Result = false;
                        if (CompareLStr(pqc.IfParam, "Wizard", 3))
                            if (who.Job != 1) Result = false;
                        if (CompareLStr(pqc.IfParam, "Taoist", 3))
                            if (who.Job != 2) Result = false;
                        break;
                    case QI_CHECKDURA:
                        {
                            PCheckItem = who.FindItemNameEx(pqc.IfParam, out count, out durasum, out duratop);
                            if (Round(duratop / 1000.0) < pqc.IfTagVal)
                                Result = false;
                        }
                        break;
                    case QI_CHECKDURAEVA:
                        {
                            PCheckItem = who.FindItemNameEx(pqc.IfParam, out count, out durasum, out duratop);
                            if (count > 0)
                            {
                                if (Round((durasum / (double)count) / 1000.0) < pqc.IfTagVal)
                                    Result = false;
                            }
                            else
                                Result = false;
                        }
                        break;
                    case QI_CHECKPKPOINT:
                        if (who.PKLevel() < pqc.IfParamVal) Result = false;
                        break;
                    case QI_CHECKLUCKYPOINT:
                        if (who.BodyLuckLevel < pqc.IfParamVal) Result = false;
                        break;
                    case QI_CHECKMON_MAP:
                        {
                            var penv = Globals.GetEnvir(pqc.IfParam);
                            if (penv != null)
                                if (Globals.GetMapMons(penv, null) < pqc.IfTagVal)
                                    Result = false;
                        }
                        break;
                    case QI_CHECKMON_AREA:
                        // 【原文】空分支
                        break;
                    case QI_CHECKHUM:
                        if (Globals.GetHumCount(pqc.IfParam) < pqc.IfTagVal)
                            Result = false;
                        break;
                    case QI_CHECKBAGGAGE:
                        {
                            if (who.CanAddItem())
                            {
                                if (pqc.IfParam != "")
                                {
                                    Result = false;
                                    var ps = Globals.GetStdItemFromName(pqc.IfParam);
                                    if (ps != null)
                                    {
                                        if (who.IsAddWeightAvailable(ps.Value.Weight))
                                            Result = true;
                                    }
                                }
                            }
                            else
                                Result = false;
                        }
                        break;
                    //11-06
                    case QI_CHECKANDDELETENAMELIST:
                        if (!CheckNameAndDeleteFromFileList(who.UserName.Value, NpcBaseDir + pqc.IfParam))
                            Result = false;
                        break;
                    //11-06
                    case QI_CHECKANDDELETEIDLIST:
                        {
                            var hum = (TUserHuman)who;
                            if (!CheckNameAndDeleteFromFileList(hum.UserId.Value, NpcBaseDir + pqc.IfParam))
                                Result = false;
                        }
                        break;
                    //6-11
                    case QI_CHECKNAMELIST:
                        if (!CheckNameFromFileList(who.UserName.Value, NpcBaseDir + pqc.IfParam))
                            Result = false;
                        break;
                    //*dq
                    case QI_IFGETDAILYQUEST:
                        if (who.GetDailyQuest() != 0) Result = false;
                        break;
                    //*dq
                    case QI_RANDOMEX:
                        if (Random(pqc.IfTagVal) >= pqc.IfParamVal) Result = false;
                        break;
                    //*dq
                    case QI_CHECKDAILYQUEST:
                        if (who.GetDailyQuest() != pqc.IfParamVal) Result = false;
                        break;

                    case QI_EQUAL:
                        {
                            n = GetPP(pqc.IfParam);
                            if (n >= 0)
                            {
                                if (n >= 0 && n <= 9)
                                {
                                    if (((TUserHuman)who).QuestParams[n] != pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 100 && n <= 109)
                                {
                                    if (Globals.GrobalQuestParams[n - 100] != pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 200 && n <= 209)
                                {
                                    if (((TUserHuman)who).DiceParams[n - 200] != pqc.IfTagVal) Result = false;
                                }
                            }
                            else
                                Result = false;
                        }
                        break;
                    case QI_LARGE:
                        {
                            n = GetPP(pqc.IfParam);
                            if (n >= 0)
                            {
                                if (n >= 0 && n <= 9)
                                {
                                    if (((TUserHuman)who).QuestParams[n] <= pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 100 && n <= 109)
                                {
                                    if (Globals.GrobalQuestParams[n - 100] <= pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 200 && n <= 209)
                                {
                                    if (((TUserHuman)who).DiceParams[n - 200] <= pqc.IfTagVal) Result = false;
                                }
                            }
                            else
                                Result = false;
                        }
                        break;
                    case QI_SMALL:
                        {
                            n = GetPP(pqc.IfParam);
                            if (n >= 0)
                            {
                                if (n >= 0 && n <= 9)
                                {
                                    if (((TUserHuman)who).QuestParams[n] >= pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 100 && n <= 109)
                                {
                                    if (Globals.GrobalQuestParams[n - 100] >= pqc.IfTagVal) Result = false;
                                }
                                else if (n >= 200 && n <= 209)
                                {
                                    if (((TUserHuman)who).DiceParams[n - 200] >= pqc.IfTagVal) Result = false;
                                }
                            }
                            else
                                Result = false;
                        }
                        break;
                }
            }
            return Result;
        }

        // ==================================================================
        // GotoQuest / GotoSay / TakeItemFromUser / TakeWItemFromUser / GiveItemToUser
        // （ObjNpc.pas 950-1173）
        // ==================================================================

        /// <summary>Big5「金幣」= 0xAA 0xF7 0xB9 0xF4（原文 CompareText(iname,'金幣')）。</summary>
        private static readonly string GOLD_NAME = Globals.Zh("金币");

        /// <summary>ObjNpc.pas 12：攻城费。</summary>
        public const int GUILDWARFEE = 30000;

        // ObjNpc.pas 349-401 的 Big5 原文（按 cp950 原字节，Latin-1 存储）
        private static readonly string MSG_LORD_DEFAULT = Globals.Zh("预备");   // 預備
        private static readonly string MSG_NO_WAR_DATE = Globals.Zh("短期内没有攻城战。\\ \\<返回/@main> ");
        private static readonly string MSG_UNDER_ATTACK = Globals.Zh("正在攻城中！\\ \\<返回/@main>");
        private static readonly string MSG_NO_WAR_LIST = Globals.Zh("我们未确定时间……\\ \\<返回/@main> ");

        /// <summary>
        /// CheckNpcSayCommand（349）：替换 NPC 台词里的 &lt;$...&gt; 宏。子类可重写。
        /// 【事实】只处理 6 个宏：$OWNERGUILD / $LORD / $GUILDWARFEE / $CASTLEWARDATE /
        /// $LISTOFWAR / $USERNAME，外加 `$STR(...)` 形式（读任务参数）。
        /// 城堡相关数据经 `Globals` 钩子转发到 Castle.pas（ObjGuild/Castle.cs）。
        /// </summary>
        public virtual void CheckNpcSayCommand(TUserHuman hum, ref string source, string tag)
        {
            string data;
            if (tag == "$OWNERGUILD")
            {
                data = Globals.GetOwnerGuildName();
                if (data == "") data = "GameManagerconsultation";
                source = ChangeNpcSayTag(source, "<$OWNERGUILD>", data);
            }
            if (tag == "$LORD")
            {
                data = Globals.GetOwnerGuildMasterName();
                if (data == "") data = MSG_LORD_DEFAULT;
                source = ChangeNpcSayTag(source, "<$LORD>", data);
            }
            if (tag == "$GUILDWARFEE")
            {
                source = ChangeNpcSayTag(source, "<$GUILDWARFEE>", DelphiString.IntToStr(GUILDWARFEE));
            }
            if (tag == "$CASTLEWARDATE")
            {
                if (!Globals.BoCastleUnderAttack())
                {
                    data = Globals.GetNextWarDateTimeStr();
                    if (data != "")
                        source = ChangeNpcSayTag(source, "<$CASTLEWARDATE>", data);
                    else source = MSG_NO_WAR_DATE;
                }
                else
                    source = MSG_UNDER_ATTACK;
                source = ReplaceChar(source, '\\', (char)0x0A);
            }
            if (tag == "$LISTOFWAR")
            {
                data = Globals.GetListOfWars();
                if (data != "")
                    source = ChangeNpcSayTag(source, "<$LISTOFWAR>", data);
                else
                    source = MSG_NO_WAR_LIST;
                source = ReplaceChar(source, '\\', (char)0x0A);
            }
            if (tag == "$USERNAME")
            {
                source = ChangeNpcSayTag(source, "<$USERNAME>", hum.UserName.Value);
            }
            if (CompareLStr(tag, "$STR(", 5))
            {
                ArrestStringEx(tag, "(", ")", out string str2);
                int n = GetPP(str2);
                if (n >= 0)
                {
                    if (n <= 9)
                        source = ChangeNpcSayTag(source, "<" + tag + ">", DelphiString.IntToStr(((TUserHuman)hum).QuestParams[n]));
                    else if (n <= 109)
                        source = ChangeNpcSayTag(source, "<" + tag + ">", DelphiString.IntToStr(Globals.GrobalQuestParams[n - 100]));
                    else if (n <= 209)
                        source = ChangeNpcSayTag(source, "<" + tag + ">", DelphiString.IntToStr(((TUserHuman)hum).DiceParams[n - 200]));
                }
            }
        }

        /// <summary>
        /// NpcSayProc（1521）：把 `&lt;...&gt;` 宏逐个交给 CheckNpcSayCommand 替换，然后整句发给玩家。
        /// 【事实】循环上限 100 次；`rst` 是**工作副本**，被替换的是外层 `str`。
        /// `fast=true` 时走 SendFastMsg。
        /// </summary>
        private void NpcSayProc(TCreature who, ref string str, bool fast)
        {
            string rst = str;
            for (int k = 0; k <= 100; k++)
            {
                if (CharCount(rst, '>') >= 1)
                {
                    rst = ArrestStringEx(rst, "<", ">", out string tag);
                    CheckNpcSayCommand((TUserHuman)who, ref str, tag);
                }
                else
                    break;
            }
            if (fast)
                who.SendFastMsg(this, RM_MERCHANTSAY, 0, 0, 0, 0, UserName.Value + "/" + str);
            else
                who.SendMsg(this, RM_MERCHANTSAY, 0, 0, 0, 0, UserName.Value + "/" + str);
        }

        /// <summary>
        /// NpcSayTitle（440-1635）：NPC 脚本主入口。
        /// 【事实】流程：
        ///   1) 若玩家当前任务 NPC 不是自己 → 清空 CurQuestNpc/CurQuest/QuestParams；
        ///   2) title='@main' → 在 Sayings 里找第一个含同名 Saying 的任务记录并挂上；
        ///   3) 找不到 → 优先沿用玩家当前 CurQuest；再不行则**从后往前**找第一条满足
        ///      CheckQuestCondition 的任务记录（后面的覆盖前面的，最终取最靠前的匹配）；
        ///   4) 在该记录的 SayingList 里找同名 Saying，逐条 Procedure：
        ///      条件成立跑 ActionList、否则跑 ElseActionList；
        ///      `DoActionList` 返回 FALSE 立即 break；
        ///      `bosaynow` 为真时立刻输出并记录 CurSayProc；
        ///   5) 最后把累积的 str 输出一次（非 fast），并记录 CurSayProc。
        /// 【原文细节】每条 Saying 只处理**第一个**同名项然后 break。
        /// </summary>
        public void NpcSayTitle(TCreature who, string title)
        {
            TQuestRecord pquest = null;
            TSayingProcedure psayproc = null;
            BatchList = new TStringList();
            BatchDelay = 1000;
            PreviousBatchDelay = 0;

            var hum = (TUserHuman)who;
            if (hum.CurQuestNpc != this)
            {
                hum.CurQuestNpc = null;
                hum.CurQuest = null;
                for (int q = 0; q < 10; q++)
                    hum.QuestParams[q] = 0;
            }

            if (DelphiString.CompareText(title, "@main") == 0)
            {
                for (int i = 0; i < Sayings.Count; i++)
                {
                    var pqr = (TQuestRecord)Sayings[i];
                    for (int j = 0; j < pqr.SayingList.Count; j++)
                    {
                        var psay = (TSayingRecord)pqr.SayingList[j];
                        if (DelphiString.CompareText(psay.Title, title) == 0)
                        {
                            pquest = pqr;
                            hum.CurQuest = pquest;
                            hum.CurQuestNpc = this;
                            break;
                        }
                    }
                    if (pquest != null) break;
                }
            }
            if (pquest == null)
            {
                if (hum.CurQuest != null)
                {
                    for (int i = Sayings.Count - 1; i >= 0; i--)
                    {
                        if (ReferenceEquals(hum.CurQuest, Sayings[i]))
                            pquest = (TQuestRecord)Sayings[i];
                    }
                }
                if (pquest == null)
                {
                    for (int i = Sayings.Count - 1; i >= 0; i--)
                    {
                        if (CheckQuestCondition((TQuestRecord)Sayings[i], who))
                        {
                            pquest = (TQuestRecord)Sayings[i];
                            hum.CurQuest = pquest;
                            hum.CurQuestNpc = this;
                        }
                    }
                }
            }
            if (pquest != null)
            {
                for (int j = 0; j < pquest.SayingList.Count; j++)
                {
                    var psay = (TSayingRecord)pquest.SayingList[j];
                    if (DelphiString.CompareText(psay.Title, title) == 0)
                    {
                        string str = "";
                        for (int m = 0; m < psay.Procs.Count; m++)
                        {
                            psayproc = (TSayingProcedure)psay.Procs[m];
                            if (psayproc == null) continue;    // 2003-09-08 nil 检查
                            BoSayNow = false;
                            if (CheckSayingCondition(psayproc.ConditionList, who))
                            {
                                // 条件成立：累加 Saying，执行 ActionList
                                str = str + psayproc.Saying;
                                if (!DoActionList(psayproc.ActionList, who))
                                    break;
                                if (BoSayNow)
                                {
                                    NpcSayProc(who, ref str, true);
                                    hum.CurSayProc = psayproc;
                                }
                            }
                            else
                            {
                                // 条件不成立：累加 ElseSaying，执行 ElseActionList
                                str = str + psayproc.ElseSaying;
                                if (!DoActionList(psayproc.ElseActionList, who))
                                    break;
                                if (BoSayNow)
                                {
                                    NpcSayProc(who, ref str, true);
                                    hum.CurSayProc = psayproc;
                                }
                            }
                        }

                        if (str != "")
                        {
                            NpcSayProc(who, ref str, false);
                            hum.CurSayProc = psayproc;
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// GotoQuest（950）：按 LocalNumber 找到任务记录挂到玩家身上，再从 '@main' 重新进入。
        /// 【事实】只处理**第一个**匹配项然后 break；找不到则什么都不做。
        /// </summary>
        public void GotoQuest(TCreature who, int num)
        {
            for (int i = 0; i < Sayings.Count; i++)
            {
                var pq = (TQuestRecord)Sayings[i];
                if (pq.LocalNumber == num)
                {
                    var hum = (TUserHuman)who;
                    hum.CurQuest = pq;
                    hum.CurQuestNpc = this;
                    NpcSayTitle(who, "@main");
                    break;
                }
            }
        }

        /// <summary>GotoSay（962）：跳转到指定按语。</summary>
        public void GotoSay(TCreature who, string saystr)
        {
            NpcSayTitle(who, saystr);
        }

        /// <summary>
        /// TakeItemFromUser（966）：从玩家身上收走物品（不检查是否够）。
        /// 【事实】
        ///   - 名字是「金幣」时走扣钱分支：`DecGold(count)` + `GoldChanged`，**不校验余额**；
        ///   - 物品按 `ItemList` **从后往前**删，取满 count 个即停；
        ///   - 每次成功都会把物品名写进 `latesttakeitem`（供 QI_ISTAKEITEM 判定）。
        /// </summary>
        public void TakeItemFromUser(TCreature who, string iname, int count)
        {
            if (DelphiString.CompareText(iname, GOLD_NAME) == 0)
            {
                who.DecGold(count);
                who.GoldChanged();
                LatestTakeItem = GOLD_NAME;

                Globals.AddUserLog("10\t" +
                    who.MapName.Value + "\t" +
                    who.CX + "\t" +
                    who.CY + "\t" +
                    who.UserName.Value + "\t" +
                    GOLD_NAME + "\t" +
                    count.ToString() + "\t" +
                    "1\t" +
                    UserName.Value);
            }
            else
            {
                for (int i = who.ItemList.Count - 1; i >= 0; i--)
                {
                    if (count <= 0) break;
                    var pu = (TUserItemRef)who.ItemList[i];
                    if (DelphiString.CompareText(Globals.GetStdItemName(pu.Value.Index), iname) == 0)
                    {
                        Globals.AddUserLog("10\t" +
                            who.MapName.Value + "\t" +
                            who.CX + "\t" +
                            who.CY + "\t" +
                            who.UserName.Value + "\t" +
                            iname + "\t" +
                            pu.Value.MakeIndex.ToString() + "\t" +
                            "1\t" +
                            UserName.Value);

                        ((TUserHuman)who).SendDelItem(pu.Value);
                        LatestTakeItem = Globals.GetStdItemName(pu.Value.Index);
                        who.ItemList.Delete(i);
                        count--;
                    }
                }
            }
        }

        /// <summary>装备槽位名 → 槽位下标；不是这些名字返回 -1。</summary>
        private static readonly (string name, int slot)[] WEAR_SLOTS =
        {
            ("[NECKLACE]", U_NECKLACE), ("[WEAPON]",    U_WEAPON),  ("[HELMET]", U_HELMET),
            ("[BUJUK]",    U_BUJUK),    ("[BELT]",      U_BELT),    ("[BOOTS]",  U_BOOTS),
            ("[CHARM]",    U_CHARM),
        };

        /// <summary>
        /// TakeWItemFromUser（1010）：从**装备栏**收走物品。
        /// 【事实】
        ///   - `[RING]` / `[ARMRING]` 先左后右，收到一件就 exit；
        ///   - 单槽位名字收走后立即 exit；
        ///   - 不认识的名字退回"按名字扫 0..12 号槽"，取满 count 即停；
        ///   - 收走时只把 `.Index` 清零，其它字段（持久等）保持不变。
        /// </summary>
        public void TakeWItemFromUser(TCreature who, string iname, int count)
        {
            void TakeSlot(int slot)
            {
                var it = who.UseItems[slot];
                if (it.Value.Index > 0)
                {
                    ((TUserHuman)who).SendDelItem(it.Value);
                    LatestTakeItem = Globals.GetStdItemName(it.Value.Index);
                    it.Value.Index = 0;
                }
            }

            if (CompareLStr(iname, "[RING]", 4))
            {
                if (who.UseItems[U_RINGL].Value.Index > 0) { TakeSlot(U_RINGL); return; }
                if (who.UseItems[U_RINGR].Value.Index > 0) { TakeSlot(U_RINGR); return; }
                return;
            }
            if (CompareLStr(iname, "[ARMRING]", 4))
            {
                if (who.UseItems[U_ARMRINGL].Value.Index > 0) { TakeSlot(U_ARMRINGL); return; }
                if (who.UseItems[U_ARMRINGR].Value.Index > 0) { TakeSlot(U_ARMRINGR); return; }
                return;
            }
            foreach (var (name, slot) in WEAR_SLOTS)
            {
                if (CompareLStr(iname, name, 4))
                {
                    TakeSlot(slot);
                    return;
                }
            }

            // 2003/03/15 COPARK 物品栏扩充：8 -> 12
            for (int i = 0; i <= 12; i++)
            {
                if (count <= 0) break;
                if (who.UseItems[i].Value.Index > 0)
                {
                    if (DelphiString.CompareText(Globals.GetStdItemName(who.UseItems[i].Value.Index), iname) == 0)
                    {
                        ((TUserHuman)who).SendDelItem(who.UseItems[i].Value);
                        LatestTakeItem = Globals.GetStdItemName(who.UseItems[i].Value.Index);
                        who.UseItems[i].Value.Index = 0;
                        count--;
                    }
                }
            }
        }

        /// <summary>
        /// GiveItemToUser（1114）：给玩家物品/金币。
        /// 【事实】
        ///   - 「金幣」走 `IncGold(count)` + `GoldChanged`；
        ///   - 物品先 `GetStdItemIndex(iname) > 0` 才处理（名字不存在直接忽略）；
        ///   - 背包放得下 → 进 `ItemList` + `SendAddItem`；
        ///     放不下 → **掉在脚下**（`DropItemDown(..., 3, FALSE, who, nil)`），日志照记。
        /// </summary>
        public void GiveItemToUser(TCreature who, string iname, int count)
        {
            if (DelphiString.CompareText(iname, GOLD_NAME) == 0)
            {
                who.IncGold(count);
                who.GoldChanged();

                Globals.AddUserLog("9\t" +
                    who.MapName.Value + "\t" +
                    who.CX + "\t" +
                    who.CY + "\t" +
                    who.UserName.Value + "\t" +
                    GOLD_NAME + "\t" +
                    count.ToString() + "\t" +
                    "1\t" +
                    UserName.Value);
            }
            else
            {
                if (Globals.GetStdItemIndex(iname) > 0)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var pu = new TUserItemRef();
                        if (who.CanAddItem())
                        {
                            if (Globals.CopyToUserItemFromName != null &&
                                Globals.CopyToUserItemFromName(iname, ref pu.Value))
                            {
                                who.ItemList.Add(pu);
                                ((TUserHuman)who).SendAddItem(pu.Value);
                                Globals.AddUserLog("9\t" +
                                    who.MapName.Value + "\t" +
                                    who.CX + "\t" +
                                    who.CY + "\t" +
                                    who.UserName.Value + "\t" +
                                    iname + "\t" +
                                    pu.Value.MakeIndex.ToString() + "\t" +
                                    "1\t" +
                                    UserName.Value);
                            }
                        }
                        else
                        {
                            if (Globals.CopyToUserItemFromName != null &&
                                Globals.CopyToUserItemFromName(iname, ref pu.Value))
                            {
                                Globals.AddUserLog("9\t" +
                                    who.MapName.Value + "\t" +
                                    who.CX + "\t" +
                                    who.CY + "\t" +
                                    who.UserName.Value + "\t" +
                                    iname + "\t" +
                                    pu.Value.MakeIndex.ToString() + "\t" +
                                    "1\t" +
                                    UserName.Value);
                                who.DropItemDown(pu.Value, 3, false, who, null);   // 背包满则掉在脚下
                            }
                        }
                    }
                }
            }
        }

        // ==================================================================
        // DoActionList（1174-1520）：QA_* 动作全集
        // ==================================================================

        /// <summary>
        /// DoActionList（1174）：依次执行动作。
        /// 返回 FALSE 表示"遇到 QA_BREAK，停止继续执行"（原文注释 `//CONTINUE 狼固`）。
        /// </summary>
        public bool DoActionList(TList alist, TCreature who)
        {
            int iparam1 = 0, iparam2 = 0, iparam3 = 0, iparam4 = 0;
            string sparam1 = "", sparam2 = "", sparam3 = "", sparam4 = "";
            bool Result = true;
            int timerval = 0;                 // 【原文】声明并清零，但从未使用
            int n, n1, n2;

            for (int i = 0; i < alist.Count; i++)
            {
                var pqa = (TQuestActionInfo)alist[i];
                switch (pqa.ActIdent)
                {
                    case QA_SET:
                        {
                            int param = Str_ToInt(pqa.ActParam, 0);
                            int tag = Str_ToInt(pqa.ActTag, 0);
                            who.SetQuestMark(param, tag);
                        }
                        break;
                    case QA_OPENUNIT:
                        {
                            int param = Str_ToInt(pqa.ActParam, 0);
                            int tag = Str_ToInt(pqa.ActTag, 0);
                            who.SetQuestOpenIndexMark(param, tag);
                        }
                        break;
                    case QA_SETUNIT:
                        {
                            int param = Str_ToInt(pqa.ActParam, 0);
                            int tag = Str_ToInt(pqa.ActTag, 0);
                            who.SetQuestFinIndexMark(param, tag);
                        }
                        break;
                    case QA_TAKE:
                        TakeItemFromUser(who, pqa.ActParam, pqa.ActTagVal);
                        break;
                    case QA_TAKEW:
                        TakeWItemFromUser(who, pqa.ActParam, pqa.ActTagVal);
                        break;
                    case QA_GIVE:
                        GiveItemToUser(who, pqa.ActParam, pqa.ActTagVal);
                        break;
                    case QA_CLOSE:
                        who.SendMsg(this, RM_MERCHANTDLGCLOSE, 0, ObjectId, 0, 0, "");
                        break;
                    case QA_RESET:
                        for (int k = 0; k < pqa.ActTagVal; k++)
                            who.SetQuestMark(pqa.ActParamVal + k, 0);
                        break;
                    case QA_RESETUNIT:
                        // 【原文】整段被注释掉，空实现
                        break;
                    case QA_MAPMOVE:
                        who.SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        who.SpaceMove(pqa.ActParam, pqa.ActTagVal, pqa.ActExtraVal, 0);
                        BoSayNow = true;
                        break;
                    case QA_MAPRANDOM:
                        who.SendRefMsg(RM_SPACEMOVE_HIDE, 0, 0, 0, 0, "");
                        who.RandomSpaceMove(pqa.ActParam, 0);
                        BoSayNow = true;
                        break;
                    case QA_BREAK:
                        Result = false;
                        break;
                    case QA_TIMERECALL:
                        {
                            var hum = (TUserHuman)who;
                            hum.BoTimeRecall = true;
                            hum.TimeRecallMap = hum.MapName.Value;
                            hum.TimeRecallX = hum.CX;
                            hum.TimeRecallY = hum.CY;
                            hum.TimeRecallEnd = GetTickCount() + (uint)(pqa.ActParamVal * 60 * 1000);
                        }
                        break;
                    case QA_BREAKTIMERECALL:
                        ((TUserHuman)who).BoTimeRecall = false;
                        break;
                    case QA_PARAM1:
                        iparam1 = pqa.ActParamVal;
                        sparam1 = pqa.ActParam;
                        break;
                    case QA_PARAM2:
                        iparam2 = pqa.ActParamVal;
                        sparam2 = pqa.ActParam;
                        break;
                    case QA_PARAM3:
                        iparam3 = pqa.ActParamVal;
                        sparam3 = pqa.ActParam;
                        break;
                    case QA_PARAM4:
                        iparam4 = pqa.ActParamVal;
                        sparam4 = pqa.ActParam;
                        break;
                    case QA_TAKECHECKITEM:
                        if (PCheckItem != null)
                            who.DeletePItemAndSend(PCheckItem);
                        break;
                    case QA_MONGEN:
                        for (int k = 0; k < pqa.ActTagVal; k++)
                        {
                            // ActTagVal: 数量；ActExtraVal: 散布范围；
                            // sparam1: map；iparam2/iparam3: x/y
                            int ixx = iparam2 - pqa.ActExtraVal + Random(pqa.ActExtraVal * 2 + 1);
                            int iyy = iparam3 - pqa.ActExtraVal + Random(pqa.ActExtraVal * 2 + 1);
                            Globals.UserEngine.AddCreatureSysop(sparam1, ixx, iyy, pqa.ActParam);
                        }
                        break;
                    case QA_MONCLEAR:
                        {
                            var ml = new TList();
                            Globals.GetMapMons(Globals.GetEnvir(pqa.ActParam), ml);
                            for (int k = 0; k < ml.Count; k++)
                            {
                                var mon = (TCreature)ml[k];
                                mon.BoNoItem = true;
                                mon.WAbil.HP = 0;
                            }
                        }
                        break;
                    case QA_MOV:
                        {
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                if (n <= 9) ((TUserHuman)who).QuestParams[n] = pqa.ActTagVal;
                                else if (n <= 109) Globals.GrobalQuestParams[n - 100] = pqa.ActTagVal;
                                else if (n <= 209) ((TUserHuman)who).DiceParams[n - 200] = pqa.ActTagVal;
                            }
                        }
                        break;
                    case QA_INC:
                        {
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                int add = pqa.ActTagVal > 1 ? pqa.ActTagVal : 1;
                                if (n <= 9) ((TUserHuman)who).QuestParams[n] += add;
                                else if (n <= 109) Globals.GrobalQuestParams[n - 100] += add;
                                else if (n <= 209) ((TUserHuman)who).DiceParams[n - 200] += add;
                            }
                        }
                        break;
                    case QA_DEC:
                        {
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                int sub = pqa.ActTagVal > 1 ? pqa.ActTagVal : 1;
                                if (n <= 9) ((TUserHuman)who).QuestParams[n] -= sub;
                                else if (n <= 109) Globals.GrobalQuestParams[n - 100] -= sub;
                                else if (n <= 209) ((TUserHuman)who).DiceParams[n - 200] -= sub;
                            }
                        }
                        break;
                    case QA_SUM:
                        {
                            n1 = 0;
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                if (n <= 9) n1 = ((TUserHuman)who).QuestParams[n];
                                else if (n <= 109) n1 = Globals.GrobalQuestParams[n - 100];
                                else if (n <= 209) n1 = ((TUserHuman)who).DiceParams[n - 200];
                            }
                            n2 = 0;
                            n = GetPP(pqa.ActTag);
                            if (n >= 0)
                            {
                                if (n <= 9) n2 = ((TUserHuman)who).QuestParams[n];
                                else if (n <= 109) n2 = Globals.GrobalQuestParams[n - 100];
                                else if (n <= 209) n2 = ((TUserHuman)who).DiceParams[n - 200];
                            }
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                // 【原文】无论目标是哪一段，累加结果都写回**下标 9**
                                if (n <= 9) ((TUserHuman)who).QuestParams[9] += n1 + n2;
                                else if (n <= 109) Globals.GrobalQuestParams[9] += n1 + n2;
                                else if (n <= 209) ((TUserHuman)who).DiceParams[9] += n1 + n2;
                            }
                        }
                        break;
                    case QA_MOVRANDOM:
                        {
                            n = GetPP(pqa.ActParam);
                            if (n >= 0)
                            {
                                if (n <= 9) ((TUserHuman)who).QuestParams[n] = Random(pqa.ActTagVal);
                                else if (n <= 109) Globals.GrobalQuestParams[n - 100] = Random(pqa.ActTagVal);
                                else if (n <= 209) ((TUserHuman)who).DiceParams[n - 200] = Random(pqa.ActTagVal);
                            }
                        }
                        break;
                    case QA_EXCHANGEMAP:
                        {
                            var envir = Globals.GetEnvir(pqa.ActParam);
                            if (envir != null)
                            {
                                var list = new TList();
                                Globals.GetAreaUsers(envir, 0, 0, 1000, list);
                                if (list.Count > 0)
                                {
                                    var hum = (TUserHuman)list[0];
                                    hum.RandomSpaceMove(MapName.Value, 0);
                                }
                            }
                            who.RandomSpaceMove(pqa.ActParam, 0);
                        }
                        break;
                    case QA_RECALLMAP:
                        {
                            var envir = Globals.GetEnvir(pqa.ActParam);
                            if (envir != null)
                            {
                                var list = new TList();
                                Globals.GetAreaUsers(envir, 0, 0, 1000, list);
                                for (int k = 0; k < list.Count; k++)
                                {
                                    var hum = (TUserHuman)list[k];
                                    hum.RandomSpaceMove(MapName.Value, 0);
                                    if (k > 20) break;
                                }
                            }
                        }
                        break;
                    case QA_BATCHDELAY:
                        BatchDelay = pqa.ActParamVal * 1000;
                        break;
                    case QA_ADDBATCH:
                        BatchList.AddObject(pqa.ActParam, BatchDelay);
                        break;
                    case QA_BATCHMOVE:
                        for (int k = 0; k < BatchList.Count; k++)
                        {
                            int delay = PreviousBatchDelay + (int)BatchList.Objects[k];
                            who.SendDelayMsg(this, RM_RANDOMSPACEMOVE, 0, 0, 0, 0, BatchList[k], delay);
                            PreviousBatchDelay = PreviousBatchDelay + (int)BatchList.Objects[k];
                        }
                        break;
                    case QA_PLAYDICE:
                        {
                            var hum = (TUserHuman)who;
                            who.SendMsg(this, RM_PLAYDICE,
                                (ushort)pqa.ActParamVal,
                                MakeLong(MakeWord((byte)hum.DiceParams[0], (byte)hum.DiceParams[1]),
                                         MakeWord((byte)hum.DiceParams[2], (byte)hum.DiceParams[3])),
                                MakeLong(MakeWord((byte)hum.DiceParams[4], (byte)hum.DiceParams[5]),
                                         MakeWord((byte)hum.DiceParams[6], (byte)hum.DiceParams[7])),
                                MakeLong((int)MakeWord((byte)hum.DiceParams[8], (byte)hum.DiceParams[9]), 0),
                                pqa.ActTag);
                            BoSayNow = true;
                        }
                        break;
                    //6-11
                    case QA_ADDNAMELIST:
                        AddNameFromFileList(who.UserName.Value, NpcBaseDir + pqa.ActParam);
                        break;
                    //6-11
                    case QA_DELETENAMELIST:
                        DeleteNameFromFileList(who.UserName.Value, NpcBaseDir + pqa.ActParam);
                        break;
                    //*DQ
                    case QA_RANDOMSETDAILYQUEST:
                        who.SetDailyQuest(pqa.ActParamVal + Random(pqa.ActTagVal - pqa.ActParamVal + 1));
                        break;
                    //*DQ
                    case QA_SETDAILYQUEST:
                        who.SetDailyQuest(pqa.ActParamVal);
                        break;

                    case QA_GOTOQUEST:
                        GotoQuest(who, pqa.ActParamVal);
                        break;
                    case QA_ENDQUEST:
                        ((TUserHuman)who).CurQuest = null;
                        break;
                    case QA_GOTO:
                        GotoSay(who, pqa.ActParam);
                        break;
                }
            }
            return Result;
        }
    }
}
