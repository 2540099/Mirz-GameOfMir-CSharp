using System;
using System.Collections.Generic;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// 跨单元的全局量与尚待移植单元的回调钩子。
    ///
    /// 【事实】Mir200 的 .pas 源码是 Big5（cp950）编码（台湾版），
    /// 因此其中的中文字符串字面量必须按 Big5 字节比较。
    /// 本移植的 string 是 Latin-1 字节映射，故这里把 Big5 字节直接写成常量。
    /// </summary>
    public static class Globals
    {
        /// <summary>svMain.MainOutMessage（日志输出，进 MainMsg 缓冲）。</summary>
        public static Action<string> MainOutMessage = str => TServerMain.MainOutMessage(str);

        /// <summary>svMain/M2Share.GetCurrentTime（服务器运行毫秒数）。</summary>
        public static Func<uint> GetCurrentTime = () => Compat.DelphiSys.GetTickCount();

        /// <summary>M2Share/svMain 的全局目录与迷你地图索引表。</summary>
        public static string MAPDIR = "";                                  // 由 svMain 初始化
        public static readonly TStringList MiniMapList = new TStringList();
        /// <summary>svMain.pas 115：MakeItemList（名字 → TStringList of 材料名/数量）。</summary>
        public static readonly TStringList MakeItemList = new TStringList();
        public static readonly TCriticalSection csShare = new TCriticalSection();
        public static readonly TCriticalSection csObjMsgLock = new TCriticalSection();

        /// <summary>金币物品名（GBK 简体「金币」，按 Latin-1 映射为字节）。</summary>
        public static readonly string GOLD_ITEM_NAME = Zh("金币");

        /// <summary>把 Big5 字节序列转成移植版使用的 Latin-1 字符串。</summary>
        public static string Big5(params byte[] bytes) => Ansi.Latin1.GetString(bytes);

        private static System.Text.Encoding _ui;
        private static System.Text.Encoding UiEnc
        {
            get
            {
                if (_ui == null)
                {
                    try { System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance); _ui = System.Text.Encoding.GetEncoding(936); }
                    catch { _ui = System.Text.Encoding.Latin1; }
                }
                return _ui;
            }
        }

        /// <summary>直接写简体中文字面量，内部按 GBK(936) 编码回字节再 Latin1 解码，等价于原来的 Big5(0x..,0x..) 调用。</summary>
        public static string Zh(string s) => Ansi.Latin1.GetString(UiEnc.GetBytes(s ?? ""));

        // 以下为 ObjBase 中的玩家提示（GBK 简体，经 Zh 按 936 编码回 Latin1 字节）
        public static readonly string MSG_MALE_DRESS = Zh("男性服饰。");
        public static readonly string MSG_FEMALE_DRESS = Zh("女性服饰。");
        public static readonly string MSG_OVERWEIGHT = Zh("过重。");
        public static readonly string MSG_NOT_SUITABLE = Zh("不适合您使用。");

        // ObjBase.pas 7189 / 7208 / 7301 的 SysMsg 前缀；秒数在调用处与「秒」两段拼接（对齐台湾原文）
        public static readonly string MSG_DEFENCEUP = Zh("防御力上升");
        public static readonly string MSG_MAGDEFENCEUP = Zh("魔法防御力上升");
        public static readonly string MSG_DCUP = Zh("攻击力增加");

        // svMain.pas 532-534 从 ini [Names] 读取，默认空串
        // 【事实】键名：Skeleton / Dragon / Dragon1
        public static string __WhiteSkeleton = "";
        public static string __ShinSu = "";
        public static string __ShinSu1 = "";

        // ObjBase.pas 2949 / 2952 / 5853 的 SysMsg 提示（GBK 简体）
        public static readonly string MSG_FIREHIT_READY = Zh("您的武器因精神火焰而炙热。");
        public static readonly string MSG_FIREHIT_ALREADY = Zh("凝聚内力失败。");
        public static readonly string MSG_RUSH_KUNG = Zh("缺乏冲撞力量。");

        /// <summary>
        // CreateMapQuestNpc 已不再需要：Envir.AddMapQuest 直接 new TMerchant（ObjNpc 已移植）。

        /// <summary>UsrEngn.UserEngine.GetStdItem（标准物品表）。ObjBase.GetRelFeature 用到。</summary>
        public static Func<ushort, TStdItem?> GetStdItem = i => UserEngine.GetStdItem(i);

        /// <summary>UsrEngn.UserEngine.GetStdItemName（按 Index 取物品名）。</summary>
        public static Func<ushort, string> GetStdItemName = i => UserEngine.GetStdItemName(i);

        /// <summary>UsrEngn.UserEngine.GetStdItemFromName（按名字取标准物品，见 UserEngine.Items.cs）。</summary>
        public static Func<string, TStdItem?> GetStdItemFromName =
            name => UserEngine.GetStdItemFromName(name);

        /// <summary>GrobalEnvir.GetEnvir（按地图名取环境）。</summary>
        public static Func<string, TEnvirnoment> GetEnvir = _ => null;

        /// <summary>UsrEngn.UserEngine.GetMapMons（地图内怪物，list 非 null 时填充）。</summary>
        public static Func<TEnvirnoment, TList, int> GetMapMons =
            (env, list) => UserEngine.GetMapMons(env, list);

        /// <summary>UsrEngn.UserEngine.GetAreaUsers（区域内玩家）。</summary>
        public static Action<TEnvirnoment, int, int, int, TList> GetAreaUsers =
            (env, x, y, range, list) => UserEngine.GetAreaUsers(env, x, y, range, list);

        /// <summary>UsrEngn.UserEngine.GetHumCount（按地图名统计人数）。</summary>
        public static Func<string, int> GetHumCount = map => UserEngine.GetHumCount(map);

        /// <summary>ObjNpc.pas：TGuildOfficial（Npcs.txt 里 race=1 的 NPC）。</summary>
        public static Func<TNormNpc> CreateGuildOfficial = () => new TGuildOfficial();

        /// <summary>ObjNpc.pas：TCastleManager（Npcs.txt 里 race=2 的 NPC）。</summary>
        public static Func<TNormNpc> CreateCastleManager = () => new TCastleManager();

        /// <summary>svMain.pas 131：GrobalQuestParams（array[0..9] of integer，由 @setgpp 或配置写入）。</summary>
        public static int[] GrobalQuestParams = new int[10];

        /// <summary>svMain.pas 250/519：!setup.txt [Names] BlackStone（黑铁矿物品名）。</summary>
        public static string __BlackStone = "";

        /// <summary>
        /// M2Share.pas 612：IsUpgradeWeaponStuff（可升级武器材料）。
        /// 【事实】StdMode ∈ {19,20,21,22,23,24,26,52,53,54}。
        /// 原文对 pstd=nil 会直接崩溃；这里返回 false（唯一偏离，避免 NRE）。
        /// </summary>
        public static bool IsUpgradeWeaponStuff(int uindex)
        {
            var pstd = GetStdItem?.Invoke((ushort)uindex);
            if (pstd == null) return false;
            int m = pstd.Value.StdMode;
            return m == 19 || m == 20 || m == 21 || m == 22 || m == 23 ||
                   m == 24 || m == 26 || m == 52 || m == 53 || m == 54;
        }

        /// <summary>UsrEngn.UserEngine.GetDefMagic（按魔法名取定义），包装成 PTDefMagic 语义。</summary>
        public static Func<string, TDefMagicRef> GetDefMagic = name =>
        {
            var d = UserEngine.GetDefMagic(name);
            return d.HasValue ? new TDefMagicRef { Value = d.Value } : null;
        };
        /// <summary>M2Share/UsrEngn 的 IsCheapStuff（是否廉价物品，不写日志）。</summary>
        public static Func<int, bool> IsCheapStuff = stdmode => stdmode >= 0 && stdmode <= 2;

        // ---- M2Share.pas 的方向工具 ----
        public static byte GetNextDirection(int sx, int sy, int dx, int dy)
        {
            int flagx, flagy;
            byte Result = (byte)Grobal2.DR_DOWN;

            if (sx < dx) flagx = 1;
            else if (sx == dx) flagx = 0;
            else flagx = -1;

            if (Math.Abs(sy - dy) > 2)
                if (sx >= dx - 1 && sx <= dx + 1) flagx = 0;

            if (sy < dy) flagy = 1;
            else if (sy == dy) flagy = 0;
            else flagy = -1;

            if (Math.Abs(sx - dx) > 2)
                if (sy > dy - 1 && sy <= dy + 1) flagy = 0;

            if (flagx == 0 && flagy == -1) Result = (byte)Grobal2.DR_UP;
            if (flagx == 1 && flagy == -1) Result = (byte)Grobal2.DR_UPRIGHT;
            if (flagx == 1 && flagy == 0) Result = (byte)Grobal2.DR_RIGHT;
            if (flagx == 1 && flagy == 1) Result = (byte)Grobal2.DR_DOWNRIGHT;
            if (flagx == 0 && flagy == 1) Result = (byte)Grobal2.DR_DOWN;
            if (flagx == -1 && flagy == 1) Result = (byte)Grobal2.DR_DOWNLEFT;
            if (flagx == -1 && flagy == 0) Result = (byte)Grobal2.DR_LEFT;
            if (flagx == -1 && flagy == -1) Result = (byte)Grobal2.DR_UPLEFT;
            return Result;
        }

        public static bool GetFrontPosition(TCreature cret, out int newx, out int newy)
        {
            var penv = cret.PEnvir;
            newx = cret.CX;
            newy = cret.CY;
            switch (cret.Dir)
            {
                case Grobal2.DR_UP: if (newy > 0) newy--; break;
                case Grobal2.DR_DOWN: if (newy < penv.MapHeight - 1) newy++; break;
                case Grobal2.DR_LEFT: if (newx > 0) newx--; break;
                case Grobal2.DR_RIGHT: if (newx < penv.MapWidth - 1) newx++; break;
                case Grobal2.DR_UPLEFT:
                    if (newx > 0 && newy > 0) { newx--; newy--; }
                    break;
                case Grobal2.DR_UPRIGHT:
                    if (newx > 0 && newy < penv.MapHeight - 1) { newx++; newy--; }
                    break;
                case Grobal2.DR_DOWNLEFT:
                    if (newx < penv.MapWidth - 1 && newy > 0) { newx--; newy++; }
                    break;
                case Grobal2.DR_DOWNRIGHT:
                    if (newx < penv.MapWidth - 1 && newy < penv.MapHeight - 1) { newx++; newy++; }
                    break;
            }
            return !(cret.CX == newx && cret.CY == newy);
        }

        /// <summary>M2Share.GetBackPosition（416）：取朝向的反方向一格（恒成功）。</summary>
        public static bool GetBackPosition(TCreature cret, out int newx, out int newy)
        {
            var penv = cret.PEnvir;
            newx = cret.CX;
            newy = cret.CY;
            switch (cret.Dir)
            {
                case Grobal2.DR_UP: if (newy < penv.MapHeight - 1) newy++; break;
                case Grobal2.DR_DOWN: if (newy > 0) newy--; break;
                case Grobal2.DR_LEFT: if (newx < penv.MapWidth - 1) newx++; break;
                case Grobal2.DR_RIGHT: if (newx > 0) newx--; break;
                case Grobal2.DR_UPLEFT:
                    if (newx < penv.MapWidth - 1 && newy < penv.MapHeight - 1) { newx++; newy++; }
                    break;
                case Grobal2.DR_UPRIGHT:
                    if (newx < penv.MapWidth - 1 && newy > 0) { newx--; newy++; }
                    break;
                case Grobal2.DR_DOWNLEFT:
                    if (newx > 0 && newy < penv.MapHeight - 1) { newx++; newy--; }
                    break;
                case Grobal2.DR_DOWNRIGHT:
                    if (newx > 0 && newy > 0) { newx--; newy--; }
                    break;
            }
            return true;
        }

        public static int GetBack(int dir)
        {
            switch (dir)
            {
                case Grobal2.DR_UP: return Grobal2.DR_DOWN;
                case Grobal2.DR_DOWN: return Grobal2.DR_UP;
                case Grobal2.DR_LEFT: return Grobal2.DR_RIGHT;
                case Grobal2.DR_RIGHT: return Grobal2.DR_LEFT;
                case Grobal2.DR_UPLEFT: return Grobal2.DR_DOWNRIGHT;
                case Grobal2.DR_UPRIGHT: return Grobal2.DR_DOWNLEFT;
                case Grobal2.DR_DOWNLEFT: return Grobal2.DR_UPRIGHT;
                case Grobal2.DR_DOWNRIGHT: return Grobal2.DR_UPLEFT;
                default: return Grobal2.DR_UP;
            }
        }

        // ---- M2Share 杂项函数（M2Share.pas 136 / 315-353 / 529-543 / 601-640）----

        /// <summary>M2Share.pas:136 ADJ_LEVEL（原始值 20，旧值 15 被注释掉）。</summary>
        public const int ADJ_LEVEL = 20;

        // M2Share.pas 138-170：三个职业的「裸体属性上限表」（TNakedAbility，20 字节）。
        // 【事实】RM_ADJUST_BONUS 的响应里按 Job 取其中一张发给客户端；
        // ServerGetAdjustBonus 的加点校验也用它作为上限（后者在 FOR_ABIL_POINT 内）。
        public static readonly TNakedAbility WarriorBonus = new TNakedAbility
        {
            DC = 17, MC = 20, SC = 20, AC = 20, MAC = 20, HP = 1, MP = 3, Hit = 20, Speed = 35,
        };
        public static readonly TNakedAbility WizzardBonus = new TNakedAbility
        {
            DC = 17, MC = 25, SC = 30, AC = 20, MAC = 15, HP = 2, MP = 1, Hit = 25, Speed = 35,
        };
        public static readonly TNakedAbility PriestBonus = new TNakedAbility
        {
            DC = 20, MC = 30, SC = 17, AC = 20, MAC = 15, HP = 2, MP = 1, Hit = 30, Speed = 30,
        };

        /// <summary>
        /// M2Share.GetBonusPoint（315）：按职业与等级计算每级可获得属性点。
        /// 【事实】三个分支都要求 lv &gt;= ADJ_LEVEL+1（21），否则返回 0；
        /// 内嵌的 adjlowlv 在当前版本只剩注释（旧公式），未参与计算。
        /// 【事实】所有调用点都在 {$IFDEF FOR_ABIL_POINT} 内，本分支未定义该宏，
        /// 因此运行时不会被调用；按原文保留以便日后开宏。
        /// </summary>
        public static int GetBonusPoint(int job, int lv)
        {
            switch (job)
            {
                case 0:
                    return lv >= ADJ_LEVEL + 1 ? DelphiSys.Round(20 + (lv / 10) * 5) : 0;
                case 1:
                    return lv >= ADJ_LEVEL + 1 ? DelphiSys.Round(27 + (lv / 10) * 8) : 0;
                case 2:
                    return lv >= ADJ_LEVEL + 1 ? DelphiSys.Round(28 + (lv / 10) * 9) : 0;
                default:
                    return 0;
            }
        }

        /// <summary>M2Share.GetLevelBonusSum（346）：sum(GetBonusPoint(job, i)), i = 2..lv。</summary>
        public static int GetLevelBonusSum(int job, int lv)
        {
            int result = 0;
            for (int i = 2; i <= lv; i++)
                result += GetBonusPoint(job, i);
            return result;
        }

        /// <summary>
        /// M2Share.GetHpMpRate（529）：把 HP%/MP% 打包成一个 word（低字节 HP%，高字节 MP%）。
        /// 【事实】Delphi 的 "/" 是浮点除法，Round 为银行家舍入；赋给 byte 时截断。
        /// 【事实】MaxHP/MaxMP 任一为 0 时走 else 分支，各自单独判零。
        /// 【事实】服务器（非 EI）源码中无任何调用点，按原文保留。
        /// </summary>
        public static ushort GetHpMpRate(TCreature cret)
        {
            if (cret.Abil.MaxHP != 0 && cret.Abil.MaxMP != 0)
            {
                return DelphiSys.MakeWord(
                    (byte)DelphiSys.Round(cret.Abil.HP / (double)cret.Abil.MaxHP * 100),
                    (byte)DelphiSys.Round(cret.Abil.MP / (double)cret.Abil.MaxMP * 100));
            }

            byte hrate = cret.Abil.MaxHP == 0
                ? (byte)0
                : (byte)DelphiSys.Round(cret.Abil.HP / (double)cret.Abil.MaxHP * 100);
            byte srate = cret.Abil.MaxMP == 0
                ? (byte)0
                : (byte)DelphiSys.Round(cret.Abil.MP / (double)cret.Abil.MaxMP * 100);
            return DelphiSys.MakeWord(hrate, srate);
        }

        /// <summary>
        /// M2Share.IsDCItem（601）：StdMode ∈ {5,6,10,11,15,19..24,26,52..54}。
        /// 【推断】原文未判 nil 直接取 pstd.StdMode（无效 Index 会访问违例）；
        /// 这里对 nil 返回 false，避免托管侧空引用。
        /// 【事实】服务器源码中无调用点，按原文保留。
        /// </summary>
        public static bool IsDCItem(int uindex)
        {
            var pstd = GetStdItem?.Invoke((ushort)uindex);
            if (pstd == null) return false;

            switch (pstd.Value.StdMode)
            {
                case 5: case 6: case 10: case 11: case 15:
                case 19: case 20: case 21: case 22: case 23: case 24: case 26:
                case 52: case 53: case 54:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// M2Share.GetTurnDir（637）：(dir + rotatecount) mod 8，用于三方向攻击的侧向命中。
        /// 【事实】Delphi 整数 mod 与 C# % 同为“向零截断”，负值时符号一致。
        /// 【事实】现存调用点在 ObjBase.pas:5346/5349，位于已被注释掉的代码块内。
        /// </summary>
        public static byte GetTurnDir(int dir, int rotatecount)
        {
            return (byte)((dir + rotatecount) % 8);
        }

        // ---- 尚未移植单元的钩子（默认安全值）----
        /// <summary>M2Share.IsTakeOnAvailable（部位与 StdMode 的匹配表）。</summary>
        public static bool IsTakeOnAvailable(int useindex, TStdItem pstd)
        {
            switch (useindex)
            {
                case Grobal2.U_DRESS: return pstd.StdMode >= 10 && pstd.StdMode <= 11;
                case Grobal2.U_WEAPON: return pstd.StdMode == 5 || pstd.StdMode == 6;
                case Grobal2.U_RIGHTHAND: return pstd.StdMode == 30;
                case Grobal2.U_NECKLACE: return pstd.StdMode == 19 || pstd.StdMode == 20 || pstd.StdMode == 21;
                case Grobal2.U_HELMET: return pstd.StdMode == 15;
                case Grobal2.U_RINGL:
                case Grobal2.U_RINGR: return pstd.StdMode == 22 || pstd.StdMode == 23;
                case Grobal2.U_ARMRINGR: return pstd.StdMode == 24 || pstd.StdMode == 26;
                case Grobal2.U_ARMRINGL: return pstd.StdMode == 24 || pstd.StdMode == 25 || pstd.StdMode == 26;
                case Grobal2.U_BUJUK: return pstd.StdMode == 25;
                case Grobal2.U_BELT: return pstd.StdMode == 54;
                case Grobal2.U_BOOTS: return pstd.StdMode == 52;
                case Grobal2.U_CHARM: return pstd.StdMode == 53;
                default: return false;
            }
        }

        /// <summary>svMain.UnbindItemList（解封药水按 Shape 映射物品名）。</summary>
        public static TStringList UnbindItemList = new TStringList();

        /// <summary>ObjBase.pas 单元级 boEnableAbusiveFilter（@DisableFilter 取反）。</summary>
        public static bool BoEnableAbusiveFilter = true;

        /// <summary>svMain.pas 501：!setup.txt 的 Share/CastleDir。</summary>
        public static string CastleDir = "D:\\";

        /// <summary>svMain.pas 530/531：!setup.txt [Names] Bee / Spider（召唤小怪的名字）。</summary>
        public static string __Bee = "";
        public static string __Spider = "";

        /// <summary>Castle.pas 的全局实例（svMain 里创建的 UserCastle）。</summary>
        public static TUserCastle UserCastle = new TUserCastle();

        /// <summary>UserCastle.OwnerGuild（城主行会）。</summary>
        public static object UserCastleOwnerGuild => UserCastle.OwnerGuild;

        /// <summary>UserEngine.SysMsgAll（UsrEngn.pas 1383）。</summary>
        public static Action<string> SysMsgAll = msg => UserEngine.SysMsgAll(msg);

        /// <summary>
        /// LocalDB.QuestDiaryList：TFrmDB.LoadQuestDiary 填充，下标 = 文件序号-1；
        /// 元素为 null 表示该序号没有日记文件；内层 List 的每项是 TQDDinfo。
        /// </summary>
        public static List<List<TQDDinfo>> QuestDiaryList = new List<List<TQDDinfo>>();

        public static string GetUnbindItemName(int shape)
        {
            for (int i = 0; i < UnbindItemList.Count; i++)
                if (UnbindItemList.Objects[i] is int v && v == shape)
                    return UnbindItemList[i];
            return "";
        }

        /// <summary>UsrEngn.CopyToUserItemFromName（按名字造一件物品）。默认走 UserEngine。</summary>
        public delegate bool CopyToUserItemFromNameDelegate(string name, ref TUserItem item);
        public static CopyToUserItemFromNameDelegate CopyToUserItemFromName =
            (string name, ref TUserItem item) => UserEngine.CopyToUserItemFromName(name, ref item);

        /// <summary>M2Share.GetMakeItemCondition（M2Share.pas 623）：MakeItem.txt 的材料清单。</summary>
        public static TStringList GetMakeItemCondition(string itemname)
        {
            for (int i = 0; i < MakeItemList.Count; i++)
            {
                if (MakeItemList[i] == itemname)
                    return MakeItemList.Objects[i] as TStringList;
            }
            return null;
        }

        /// <summary>M2Share 的客户端校验值（RM_LOGON 的 SM_CHECK_CLIENTVALID）。</summary>
        public static int ClientCheckSumValue1, ClientCheckSumValue2, ClientCheckSumValue3;

        /// <summary>Magic.pas：魔法升级时的特殊能力触发。</summary>
        public static Action<TCreature, TUserMagic> CheckMagicSpecialAbility =
            (c, pum) => c.CheckMagicSpecialAbility(pum);

        /// <summary>Guild.pas：行会名。</summary>
        public static Func<TCreature, string> GetGuildName = c => c.MyGuild is TGuild g ? g.GuildName : "";

        /// <summary>Castle.pas：城堡名（行会成员显示「行会名+城堡名」时用）。</summary>
        public static Func<TCreature, string> GetCastleName = _ => UserCastle.CastleName;

        /// <summary>GetThisCharColor（名字颜色），转发到 TCreature.CharColor.cs。</summary>
        public static Func<TUserHuman, TCreature, int> GetThisCharColor = (h, c) => h.GetThisCharColor(c);

        /// <summary>Castle.pas：目标行会是否为本城堡的主人。</summary>
        public static Func<TCreature, bool> IsOurCastle = c => UserCastle.IsOurCastle(c.MyGuild as TGuild);

        // ---- Castle.pas ----
        /// <summary>UserCastle.OwnerGuildName（城主行会名）。</summary>
        public static Func<string> GetOwnerGuildName = () => UserCastle.OwnerGuildName;
        /// <summary>UserCastle.OwnerGuild.GetGuildMaster（城主名）。</summary>
        public static Func<string> GetOwnerGuildMasterName =
            () => UserCastle.OwnerGuild != null ? UserCastle.OwnerGuild.GetGuildMaster() : "";
        /// <summary>UserCastle.BoCastleUnderAttack（全局攻城状态，无参版本）。</summary>
        public static Func<bool> BoCastleUnderAttack = () => UserCastle.BoCastleUnderAttack;
        /// <summary>UserCastle.GetNextWarDateTimeStr（下次攻城时间文本）。</summary>
        public static Func<string> GetNextWarDateTimeStr = () => UserCastle.GetNextWarDateTimeStr();
        /// <summary>UserCastle.GetListOfWars（攻城列表文本）。</summary>
        public static Func<string> GetListOfWars = () => UserCastle.GetListOfWars();

        /// <summary>UsrEngn.CryCry（范围内喊话广播）。</summary>
        public static Action<ushort, TEnvirnoment, int, int, int, string> CryCry =
            (msgtype, env, x, y, wide, saying) => UserEngine.CryCry(msgtype, env, x, y, wide, saying);

        /// <summary>M2Share 的夜间半价配置。</summary>
        public static bool DiscountForNightTime;
        public static int HalfFeeStart, HalfFeeEnd;

        /// <summary>服务器当前时间（Delphi Now）。</summary>
        public static Func<DateTime> GetNow = () => DateTime.Now;

        /// <summary>TUserHuman.WriteConLog（连接时长日志）。</summary>
        public static Action<TCreature> WriteConLog = c => (c as TUserHuman)?.WriteConLog();

        /// <summary>
        /// 行会战安全区颜色刷新（ObjBase.pas 11904-11912）：
        /// 有敌会且进出安全区状态变化时 ChangeNameColor。
        /// </summary>
        public static Action<TCreature> GuildWarSafeZoneTick = c =>
        {
            if (c is TUserHuman hum && hum.MyGuild is TGuild g && g.KillGuilds.Count > 0)
            {
                bool flag = c.InGuildWarSafeZone();
                if (hum.boGuildwarsafezone != flag)
                {
                    hum.boGuildwarsafezone = flag;
                    c.ChangeNameColor();
                }
            }
        };

        /// <summary>城堡归属/攻城结算（ObjBase.pas 11915-11937）。</summary>
        public static Action<TCreature> CastleOperateTick = c =>
        {
            var uc = UserCastle;
            if (!uc.BoCastleUnderAttack) { c.BoInFreePKArea = false; return; }
            if (!ReferenceEquals(c.PEnvir, uc.CorePEnvir)) return;
            if (c.MyGuild is TGuild g && !uc.IsCastleMember(c as TUserHuman) && uc.IsRushCastleGuild(g))
            {
                if (uc.CheckCastleWarWinCondition(g))
                {
                    uc.ChangeCastleOwner(g);
                    SendInterMsg?.Invoke(Grobal2.ISM_CHANGECASTLEOWNER, ServerIndex, g.GuildName);
                    if (uc.GetRushGuildCount() <= 1)
                        uc.FinishCastleWar();
                }
            }
        };

        /// <summary>加速外挂检测日志（原文受 BoViewHackCode 控制）。</summary>
        public static Action<TCreature, string> OnSpeedHackDetected = (c, tag) =>
        {
            if (!BoViewHackCode) return;
            var now = DateTime.Now;
            MainOutMessage?.Invoke("[" + tag + "] " + c.UserName.Value + " " +
                                   now.Hour + ":" + now.Minute.ToString("00") + ":" + now.Second.ToString("00"));
        };

        /// <summary>svMain.StartPoints（安全区中心点，名字 + 打包坐标）。</summary>
        public static TStringList StartPoints = new TStringList();

        /// <summary>svMain.EventItemList（@AddToItemEvent 的礼包清单；值 = 起始编号 + 序号）。</summary>
        public static TStringList EventItemList = new TStringList();
        /// <summary>svMain.EventItemGifeBaseNumber（礼包起始编号，默认 0）。</summary>
        public static int EventItemGifeBaseNumber;

        /// <summary>Castle.pas：该地图是否城堡战区（按玩家所在地图与坐标）。</summary>
        public static Func<TCreature, TEnvirnoment, bool> IsCastleWarArea =
            (c, env) => UserCastle.IsCastleWarArea(env, c.CX, c.CY);

        /// <summary>Guild.pas：GetGuildRelation（转发到 TCreature 实现）。</summary>
        public static Func<TCreature, TCreature, int> GetGuildRelation = (a, b) => a.GetGuildRelation(a, b);

        /// <summary>Guild.pas：目标名字是否属于本行会。</summary>
        public static Func<TCreature, string, bool> IsGuildMember = (c, name) => c.MyGuild is TGuild g && g.IsMember(name);

        /// <summary>Guild.pas：两者是否同盟行会。</summary>
        public static Func<TCreature, TCreature, bool> IsAllyGuild = (a, b) =>
            a.MyGuild is TGuild ga && b.MyGuild is TGuild gb && ga.IsAllyGuild(gb);
        /// <summary>Magic.pas 的全局实例（svMain 里创建的 MagicMan）。</summary>
        public static TMagicManager MagicMan = new TMagicManager();

        /// <summary>Magic.pas：MagMakePrivateTransparent（透明术）。</summary>
        public static Action<TCreature, int> MagMakePrivateTransparent = (c, t) => MagicMan.MagMakePrivateTransparent(c, t);

        /// <summary>M2Share.GetNextPosition（算出某方向 dis 格后的坐标）。</summary>
        public static bool GetNextPosition(TEnvirnoment penv, int sx, int sy, int dir, int dis,
                                           out int newx, out int newy)
        {
            newx = sx;
            newy = sy;
            switch (dir)
            {
                case Grobal2.DR_UP: if (newy > dis - 1) newy = newy - dis; break;
                case Grobal2.DR_DOWN: if (newy < penv.MapHeight - dis) newy = newy + dis; break;
                case Grobal2.DR_LEFT: if (newx > dis - 1) newx = newx - dis; break;
                case Grobal2.DR_RIGHT: if (newx < penv.MapWidth - dis) newx = newx + dis; break;
                case Grobal2.DR_UPLEFT:
                    if (newx > dis - 1 && newy > dis - 1) { newx -= dis; newy -= dis; }
                    break;
                case Grobal2.DR_UPRIGHT:
                    if (newx > dis - 1 && newy < penv.MapHeight - dis) { newx += dis; newy -= dis; }
                    break;
                case Grobal2.DR_DOWNLEFT:
                    if (newx < penv.MapWidth - dis && newy > dis - 1) { newx -= dis; newy += dis; }
                    break;
                case Grobal2.DR_DOWNRIGHT:
                    if (newx < penv.MapWidth - dis && newy < penv.MapHeight - dis) { newx += dis; newy += dis; }
                    break;
            }
            return !(sx == newx && sy == newy);
        }

        /// <summary>Event.pas 的 TEventManager（svMain 里创建的 EventMan）。</summary>
        public static TEventManager EventMan = new TEventManager();

        /// <summary>M2Share/UsrEngn 的全局神圣战甲术围栏列表（HolySeizeList）。</summary>
        public static TList HolySeizeList = new TList();

        // ---- ItemMan（itmunit.cs 已移植）的背包升级/未鉴定处理 ----
        /// <summary>UsrEngn.RandomUpgradeItem：随机加属性（ItemMan.UpgradeRandom*）。</summary>
        public static Action<TUserItemRef> RandomUpgradeItem = pu => UserEngine.RandomUpgradeItem(pu);
        /// <summary>UsrEngn.RandomSetUnknownItem：随机设置未鉴定属性。</summary>
        public static Action<TUserItemRef> RandomSetUnknownItem = pu => UserEngine.RandomSetUnknownItem(pu);
        /// <summary>UsrEngn.AddCreatureSysop 里把新怪登记到刷怪区（MonList[n].Mons）的动作。</summary>

        /// <summary>UsrEngn.pas 的全局实例（svMain 里创建）。目前只含怪物工厂部分。</summary>
        public static TUserEngine UserEngine = new TUserEngine();

        // ---- svMain 主循环（RunTimerTimer）的连接点 ----
        /// <summary>svMain.ServerReady：启动流程走完后才开跑主循环。</summary>
        public static bool ServerReady = false;

        /// <summary>RunSocket.Run（网关 socket 收发）。默认绑定到全局 RunSocket 实例。</summary>
        public static Action RunSocket = () => RunSocketInstance.Run();

        // ---- RunSock / !setup.txt ----
        /// <summary>svMain 创建的全局 RunSocket 实例。</summary>
        public static TRunSocket RunSocketInstance = new TRunSocket();
        /// <summary>把一块数据写到网关 socket；返回 false 表示本帧发不出去。</summary>
        public static Func<int, byte[], bool> SendToGate;
        /// <summary>ConnectTimerTimer（svMain.pas 1212）：DBSocket 未开则重开（DB 通道见 svMain/DBSocket.cs）。</summary>
        public static Action DBReconnect = () => { if (DBSocket != null && !DBSocket.Active) DBSocket.Active = true; };
        /// <summary>UsrEngn.ProcessUserMessage：把客户端 CM_ 指令交给角色。</summary>
        public static Action<TUserHuman, TDefaultMessage, string> ProcessUserMessage
            = (h, m, b) => UserEngine.ProcessUserMessage(h, m, b);
        /// <summary>RunSock.DoClientCertification：登录认证阶段。默认走全局 RunSocket 实例。</summary>
        public static Action<int, TUserInfo, int, string> DoClientCertification =
            (gindex, puser, shandle, data) =>
                RunSocketInstance.DoClientCertification(gindex, puser, shandle, data);

        /// <summary>
        /// !setup.txt：SendBlock / CheckBlock / GateLoad。
        /// 默认值取自 svMain.pas 19-22（SENDBLOCK=1024、SENDCHECKBLOCK=4096、GATELOAD=10）。
        /// </summary>
        public static int SENDBLOCK = 1024;
        public static int SENDCHECKBLOCK = 4096;
        public static int GATELOAD = 10;
        /// <summary>svMain 的 LogUDP.SendStream（用户流水日志 UDP 上报）。</summary>
        public static Action<string> LogUdpSend = s => TServerMain.SendLogUdp(s);
        /// <summary>FrmIDSoc.Initialize（登录服连接）。</summary>
        public static Action FrmIDSocInitialize;
        /// <summary>FrnEngn.pas 的全局实例（svMain 里创建的 FrontEngine）。</summary>
        public static TFrontEngine FrontEngine;
        /// <summary>FrontEngine.Resume（存档线程）。</summary>
        public static Action FrontEngineResume = () => FrontEngine?.Resume();
        /// <summary>FrmIDSoc.DecodeSocStr（区服间消息解码）。</summary>
        public static Action DecodeSocStr;
        /// <summary>InterServerMsg.pas 的全局实例（主服的消息总线）。</summary>
        public static TFrmSrvMsg SrvMsg = new TFrmSrvMsg();
        /// <summary>MasSock.pas 的 TFrmMasSoc（监听 5600，向所有已连接服务器广播）。</summary>
        public static TFrmMasSoc MasSoc = new TFrmMasSoc();
        /// <summary>子服连主服的客户端实例（InterMsgClient.pas）。</summary>
        public static TFrmMsgClient MsgClient = new TFrmMsgClient();
        /// <summary>子服连主服的实际发送钩子（socket, 文本）。</summary>
        public static Action<object, string> MsgClientSendText;
        /// <summary>子服发起重连（宿主真正建立 socket）。</summary>
        public static Action MsgClientConnect;
        /// <summary>子服发往主服的报文入口（UserEngine.SendInterServerMsg 使用）。</summary>
        public static Action<string> MsgClientSend = msg => MsgClient?.SendSocket(msg);
        /// <summary>区服间 socket 的实际发送钩子（socket, 文本）。</summary>
        public static Action<object, string> InterServerSendText;
        /// <summary>区服消息总线的监听端口（Initialize 记录）。</summary>
        public static int InterServerListenPort;
        /// <summary>MasSock.pas 的监听端口（固定 5600，宿主负责真正监听）。</summary>
        public static int MasSockListenPort;
        /// <summary>FrmSrvMsg.Run（主服转发）。</summary>
        public static Action SrvMsgRun = () => SrvMsg?.Run();
        /// <summary>FrmMsgClient.Run（子服连接）。</summary>
        public static Action MsgClientRun = () => MsgClient?.Run();

        /// <summary>UsrEngn.GetRealUserCount（= RunUserList.Count）。</summary>
        public static Func<int> GetRealUserCount = () => UserEngine.GetRealUserCount();
        /// <summary>NoticeM.pas 的全局实例。</summary>
        public static TNoticeManager NoticeMan = new TNoticeManager();
        /// <summary>NoticeMan.RefreshNoticeList。</summary>
        public static Action RefreshNoticeList = () => NoticeMan.RefreshNoticeList();
        /// <summary>UserCastle.SaveAll。</summary>
        public static Action SaveAllCastles = () => UserCastle.SaveAll();
        /// <summary>UserCastle.Run。</summary>
        public static Action RunUserCastle = () => UserCastle.Run();
        /// <summary>GuildMan.CheckGuildWarTimeOut（Guild.pas 1052）。</summary>
        public static Action CheckGuildWarTimeOut = () => GuildMan.CheckGuildWarTimeOut();
        /// <summary>FrmIDSoc.SendUserCount。</summary>
        public static Action<int> SendUserCount = n => IdSrv?.SendUserCount(n);
        /// <summary>UsrEngn.ShutUpList（禁言到期表，Objects[i] 存到期 GetCurrentTime）。</summary>
        public static TStringList ShutUpList = new TStringList();

        // ---- ProcessMonsters / RegenMonsters 依赖的全局配置 ----
        /// <summary>
        /// !setup.txt 的 MonLimit / ZenLimit / NpcLimit（毫秒预算）。
        /// 默认值取自 svMain.pas 423-428（30/5/5）；读 ini 后覆盖。
        /// </summary>
        public static int MonLimitTime = 30;
        public static int ZenLimitTime = 5;
        public static int NpcLimitTime = 5;
        /// <summary>在线人数接近上限时的刷怪加速档位（svMain.pas 482-483 的 ini 缺省 500/300）。</summary>
        public static int ZenFastStep = 300;
        public static int UserFullCount = 500;
        /// <summary>UsrEngn.GetUserCount（在线总数）。</summary>
        public static Func<int> GetUserCount = () => UserEngine.GetUserCount();
        /// <summary>svMain 的状态栏文字（LatestGenStr / LatestMonStr）。</summary>
        public static string LatestGenStr = "";
        public static string LatestMonStr = "";

        // ObjBase.pas 13984：交易取消提示（GBK 简体）
        public static readonly string MSG_DEALCANCEL = Zh("交易取消。");

        // ObjBase.pas 13935/13940：交易提示（GBK 简体）
        public static readonly string MSG_DEAL_WANT = Zh("和您开始交易。");
        // ObjBase.pas 14162 / 14248（GBK 简体）
        public static readonly string MSG_DEAL_CHANGED = Zh("您太快按下交易键");
        public static readonly string MSG_DEAL_OK = Zh("交易完成。");

        public static readonly string MSG_DEAL_UNABLE = Zh("对方拒绝和您交易。");

        // ObjBase.pas 14264：对方尚未确认（GBK 简体）
        public static readonly string MSG_DEAL_CONFIRM = Zh("请要求对方按下交易按键。");

        // ObjBase.pas 13452：挖肉时无物品可拿（GBK 简体）
        public static readonly string MSG_BUTCH_EMPTY = Zh("没有获得任何东西。");

        /// <summary>svMain.pas 203/502：EnvirDir（!setup.txt 的 Share/EnvirDir，默认 '.\Envir\'）。</summary>
        public static string EnvirDir = ".\\Envir\\";

        /// <summary>svMain.FrmMain.Caption 赋值（载入地图时的进度文字）。</summary>
        public static Action<string> SetMainCaption = s => TServerMain.SetMainCaption(s);
        /// <summary>svMain.FrmMain.RefreshForm。</summary>
        public static Action RefreshMainForm = () => Forms.TFrmMain.Instance?.Refresh();

        /// <summary>FrmMain.DBSocket（TClientSocket → TDBSocketClient）。</summary>
        public static TDBSocketClient DBSocket = new TDBSocketClient();
        /// <summary>svMain.pas 1278：DBConnected（FrmMain.DBSocket 是否已连接）。</summary>
        public static Func<bool> DBSocketConnected = () => DBSocket != null && DBSocket.Connected;
        /// <summary>FrmMain.DBSocket.Socket.SendText（DB 通道发送）。</summary>
        public static Action<string> DBSendText = s => DBSocket?.SendText(s);
        /// <summary>svMain.pas：ServerClosing（关服中，DB 通道不再发关人包）。</summary>
        public static bool ServerClosing;

        // ---- svMain.pas 141-144 / 240-244（!setup.txt 读取）----
        public static int TestLevel = 1;
        public static int TestGold = 0;
        public static int TestServerMaxUser = 5000;
        public static bool BoServiceMode;
        public static string __ClothsForMan = "";
        public static string __ClothsForWoman = "";
        public static string __WoodenSword = "";
        public static string __Candle = "";
        public static string __BasicDrug = "";

        // ---- svMain.pas 435-539：!setup.txt 其余项 ----
        public static string ServerName = "";
        public static int ServerNumber = 0;
        public static bool BoNonPKServer;
        public static bool BoViewHackCode = true;
        public static bool BoViewAdmissionfail;
        public static string DefHomeMap = "0";
        public static int DefHomeX = 289;
        public static int DefHomeY = 618;
        public static string MsgServerAddress = "";
        public static int MsgServerPort = 0;
        public static string LogServerAddress = "";
        public static int LogServerPort = 0;
        public static string ShareBaseDir = "D:\\";
        public static int ShareFileNameNum = 1;
        public static string ShareVentureDir = "D:\\";
        public static string ConLogBaseDir = "D:\\";
        public static string ClientFileName1 = "", ClientFileName2 = "", ClientFileName3 = "";

        public static string __GoldStone = "", __SilverStone = "", __SteelStone = "", __CopperStone = "";
        public static string __Gem1Stone = "", __Gem2Stone = "", __Gem3Stone = "", __Gem4Stone = "";
        public static string __ZumaMonster1 = "", __ZumaMonster2 = "", __ZumaMonster3 = "", __ZumaMonster4 = "";
        public static string __WomaHorn = "", __ZumaPiece = "";

        public static int SENDAVAILABLEBLOCK = 7999;
        public static int BUILDGUILDFEE = 1000000;
        public static int SocLimitTime = 10;
        public static int DecLimitTime = 20;

        /// <summary>svMain.pas 402：.\Log\yyyy-M-d.h-m.log。</summary>
        public static string ErrorLogFile = "";

        /// <summary>svMain.pas 363：StartupQuest 的隐藏 NPC（开机任务入口）。</summary>
        public static TMerchant StartupQuestNpc;

        /// <summary>svMain 的日志缓冲（MainOutMessage / AddUserLog / AddConLog 写入）。</summary>
        public static TStringList MainMsg = new TStringList();
        public static TStringList UserLogs = new TStringList();
        public static TStringList UserConLogs = new TStringList();

        /// <summary>Notice\LineNotice.txt / LineHelp.txt。</summary>
        public static TStringList LineNoticeList = new TStringList();
        public static TStringList LineHelpList = new TStringList();

        /// <summary>svMain.pas 384：认证号 / 物品流水号。</summary>
        public static int FCertify = 0;
        public static int FItemNumber = 0;

        /// <summary>svMain.GetMyDegree（按用户名查权限等级）。</summary>
        public static Func<string, int> GetMyDegree = name => UserEngine.GetMyDegree(name);

        /// <summary>UsrEngn.FindOtherServerUser（跨服找玩家）。</summary>
        public static FindOtherServerUserDelegate FindOtherServerUser =
            (string name, out int svi) => UserEngine.FindOtherServerUser(name, out svi);
        public delegate bool FindOtherServerUserDelegate(string name, out int serverindex);

        /// <summary>TGuild.GuildMsg（Guild.pas 169）。</summary>
        public static Action<object, string> GuildMsg = (guild, msg) =>
        {
            if (guild is TGuild g) g.GuildMsg(msg);
        };

        /// <summary>TGuild.GuildName（Guild.pas）。</summary>
        public static Func<object, string> GuildNameOf = guild => guild is TGuild g ? g.GuildName : "";

        /// <summary>svMain.pas 497/498：!setup.txt 的 Share/GuildDir、Share/GuildFile。</summary>
        public static string GuildDir = "D:\\";
        public static string GuildFile = "D:\\";

        /// <summary>Guild.pas 的全局实例（svMain 里创建的 GuildMan）。</summary>
        public static TGuildManager GuildMan = new TGuildManager();

        /// <summary>svMain.TotalUserCount（全服在线总数，由 IdSrvClient 更新）。</summary>
        public static int TotalUserCount;
        /// <summary>GuildMan.GetGuildFromMemberName（Guild.pas 1003）。</summary>
        public static Func<string, object> GetGuildFromMemberName = name => GuildMan.GetGuildFromMemberName(name);
        /// <summary>TGuild.MemberLogin（Guild.pas 354）。</summary>
        public static Action<TUserHuman, object> GuildMemberLogin = (hum, guild) =>
        {
            if (guild is TGuild g)
            {
                // 台湾 ObjBase.pas@8786：GuildRankName := TGuild(MyGuild).MemberLogin(self, GuildRank)
                // 返回值是职称名，原移植版丢弃了它 → 登录已有行会的角色，装备栏行会名后没有职位。
                int grank;
                hum.GuildRankName = g.MemberLogin(hum, out grank);
                hum.GuildRank = grank;
            }
        };

        /// <summary>IdSrvClient.pas 的全局实例。</summary>
        public static TFrmIDSoc IdSrv = new TFrmIDSoc();
        /// <summary>登录服地址/端口（Initialize 记录，监听重连由宿主执行）。</summary>
        public static string IdSrvAddress = "";
        public static int IdSrvPort;
        /// <summary>登录服实际发送钩子（socket, 文本）。</summary>
        public static Action<object, string> IdSrvSendText;
        /// <summary>登录服发起连接（宿主执行）。</summary>
        public static Action IdSrvConnect;

        /// <summary>点卡用量统计（GetUsageInformation / @信息密码 使用）。</summary>
        public static int CurrentMonthlyCard;
        public static int TotalTimeCardUsage;
        public static int LastMonthTotalTimeCardUsage;
        public static int GrossTimeCardUsage;
        public static int GrossResetCount;

        // svMain.pas 148-149：公告拉取开关与时间戳。
        // 【事实】这两者是 svMain 的单元级全局量（不是角色字段），
        // 由数值口令 KIL_SERVER_PASSWD 置位，Operate 的火系技能复位分支读取。
        public static bool BoGetGetNeedNotice;
        public static uint GetGetNoticeTime;

        /// <summary>FrmIDSoc.SendUserClose（登录服通知）。</summary>
        public static Action<string, int> SendUserClose = (uid, cert) => IdSrv?.SendUserClose(uid, cert);

        /// <summary>M2Share.AddConLog（连接日志）。</summary>
        public static Action<string> AddConLog = str => TServerMain.AddConLog(str);
        /// <summary>FrmIDSoc.SendGameTimeOfTimeCardUser（点卡用户计时；原文函数体被注释）。</summary>
        public static Action<string, int> SendGameTimeOfTimeCardUser = (uid, minutes) => IdSrv?.SendGameTimeOfTimeCardUser(uid, minutes);
        /// <summary>UsrEngn.GetAreaUserCount（区域内人数）。默认走 GetAreaUsers 统计。</summary>
        public static Func<TEnvirnoment, int, int, int, int> GetAreaUserCount = (env, x, y, range) =>
        {
            var list = new TList();
            GetAreaUsers(env, x, y, range, list);
            return list.Count;
        };

        /// <summary>TFrontEngine.UserSocketHasClosed（FrnEngn.pas 96）。</summary>
        public static Action<object, int, int> UserSocketHasClosed =
            (engine, gindex, uhandle) => FrontEngine?.UserSocketHasClosed(gindex, uhandle);

        /// <summary>LocalDB.FrmDB.LoadNpcDef（NPC 脚本解析）。</summary>
        public static Action<TNormNpc, string, string> LoadNpcDef =
            (npc, dir, name) => Forms.TFrmDB.LoadNpcDef(npc, dir, name);

        /// <summary>LocalDB.FrmDB.WriteMarketPrices（写市场物价表）。</summary>
        public static Action<TMerchant, string> WriteMarketPrices =
            (merc, name) => Forms.TFrmDB.WriteMarketPrices(merc, name);

        /// <summary>LocalDB.FrmDB.WriteMarketSavedGoods（写市场库存）。</summary>
        public static Action<TMerchant, string> WriteMarketSavedGoods =
            (merc, name) => Forms.TFrmDB.WriteMarketSavedGoods(merc, name);

        /// <summary>LocalDB.FrmDB.LoadMarketDef（读市场脚本定义）。</summary>
        public static Action<TMerchant, string, string, bool> LoadMarketDef =
            (merc, dir, name, boLoad) => Forms.TFrmDB.LoadMarketDef(merc, dir, name, boLoad);

        /// <summary>LocalDB.FrmDB.LoadMarketSavedGoods（读市场库存）。</summary>
        public static Action<TMerchant, string> LoadMarketSavedGoods =
            (merc, name) => Forms.TFrmDB.LoadMarketSavedGoods(merc, name);

        /// <summary>LocalDB.FrmDB.LoadMarketPrices（读市场物价）。</summary>
        public static Action<TMerchant, string> LoadMarketPrices =
            (merc, name) => Forms.TFrmDB.LoadMarketPrices(merc, name);

        /// <summary>LocalDB.FrmDB.LoadMarketUpgradeInfos（读升级清单）。</summary>
        public static Func<string, TList, int> LoadMarketUpgradeInfos =
            (name, list) => Forms.TFrmDB.LoadMarketUpgradeInfos(name, list);

        /// <summary>LocalDB.FrmDB.WriteMarketUpgradeInfos（写升级清单）。</summary>
        public static Func<string, TList, int> WriteMarketUpgradeInfos =
            (name, list) => Forms.TFrmDB.WriteMarketUpgradeInfos(name, list);

        /// <summary>UsrEngn.UserEngine.GetStdItemIndex（按名字取物品 Index，见 UserEngine.Items.cs）。</summary>
        public static Func<string, int> GetStdItemIndex =
            name => UserEngine.GetStdItemIndex(name);

        /// <summary>Castle.pas：UserCastle.PayTax（城堡税收 5%）。</summary>
        public static Action<int> PayTax = price => UserCastle.PayTax(price);

        /// <summary>
        /// TNormNpc.UserCall。基类实现是空的（原文如此），真正的行为在 TMerchant 等子类里；
        /// 传进来的不是 TNormNpc 时显式抛错，避免静默。
        /// </summary>
        public static Action<TCreature, TUserHuman> NpcUserCall = (npc, hum) =>
        {
            if (npc is TNormNpc n) n.UserCall(hum);
            else NotPorted.Throw("TNormNpc.UserCall（目标不是 TNormNpc）");
        };

        /// <summary>M2Share.MirDayTime（昼夜亮度，由主循环按时间刷新）。</summary>
        public static byte MirDayTime = 0;

        /// <summary>NoticeMan.GetNoticList（NoticeM.pas 68）。</summary>
        public static Func<string, TStringList> GetNoticeList = name =>
        {
            var l = new TStringList();
            NoticeMan.GetNoticList(name, l);
            return l;
        };
        /// <summary>FrontEngine.HasServerHeavyLoad（存盘压力过高时暂停新登录/存盘）。</summary>
        public static Func<bool> HasServerHeavyLoad = () => FrontEngine != null && FrontEngine.HasServerHeavyLoad();
        /// <summary>UsrEngn.SavePlayer（把角色写回数据库）。</summary>
        public static Action<TUserHuman> SavePlayer = hum => UserEngine.SavePlayer(hum);
        /// <summary>UsrEngn.ClosePlayer（登记待关闭玩家）。</summary>
        public static Action<TUserHuman> ClosePlayer = hum => UserEngine.ClosePlayer(hum);
        /// <summary>RunSocket.CloseUser（断开网关上的连接）。</summary>
        public static Action<int, int> CloseUserSocket =
            (gateindex, uhandle) => RunSocketInstance.CloseUser(gateindex, uhandle);
        /// <summary>UsrEngn.SendInterMsg（跨服状态广播）。</summary>
        public static Action<int, int, string> SendInterMsg =
            (ident, svidx, msgstr) => UserEngine.SendInterMsg(ident, svidx, msgstr);

        /// <summary>Event.pas 的 TEventManager.FindEvent（转发到 EventMan）。</summary>
        public static Func<TEnvirnoment, int, int, int, TEvent> FindEvent = (p, x, y, t) => EventMan.FindEvent(p, x, y, t);

        /// <summary>Castle.pas：能否进入城堡核心（OwnerGuild 成员或对应城墙已毁）。</summary>
        public static Func<int, int, TUserHuman, bool> CanEnteranceCoreCastle =
            (x, y, hum) => UserCastle.CanEnteranceCoreCastle(x, y, hum);
        /// <summary>M2Share/svMain 的全局环境列表（TEnvirList）。</summary>
        public static TEnvirList GrobalEnvir = new TEnvirList();

        /// <summary>M2Share.ServerIndex（本机服务器编号）。</summary>
        public static int ServerIndex = 0;

        /// <summary>svMain 的抽奖统计全局变量（不是 TCreature 字段）。</summary>
        public static int LottoSuccess, LottoFail, Lotto1, Lotto2, Lotto3, Lotto4, Lotto5, Lotto6;

        /// <summary>Castle.pas：城堡是否正在被攻城（UserCastle.BoCastleUnderAttack）。</summary>
        public static Func<TCreature, bool> IsCastleUnderAttack = _ => UserCastle.BoCastleUnderAttack;

        /// <summary>Castle.pas：当前地图是否为城堡核心（PEnvir = UserCastle.CorePEnvir）。</summary>
        public static Func<TCreature, TEnvirnoment, bool> IsCastleCoreEnvir =
            (_, env) => ReferenceEquals(env, UserCastle.CorePEnvir);
        /// <summary>M2Share.BoVentureServer（冒险服：击杀不给经验）。</summary>
        public static bool BoVentureServer = false;

        /// <summary>三方战场死亡结算（ObjBase.pas 2767-2785）。</summary>
        public static Action<TCreature, TCreature> OnFight3ZoneDeath = (c, hiter) =>
        {
            if (c.MyGuild is TGuild mg)
                mg.TeamFightWhoDead(c.UserName.Value);

            if (hiter != null && hiter.MyGuild is TGuild lg && c.MyGuild is TGuild mg2)
            {
                lg.TeamFightWhoWinPoint(hiter.UserName.Value, 100);
                string str = lg.GuildName + ":" + DelphiString.IntToStr(lg.MatchPoint) + "  " +
                             mg2.GuildName + ":" + DelphiString.IntToStr(mg2.MatchPoint);
                UserEngine.CryCry(Grobal2.RM_CRY, c.PEnvir, c.CX, c.CY, 10000, "- " + str);
            }
        };

        /// <summary>M2Share.BoTestServer（经验翻倍 / 日志开关）。</summary>
        public static bool BoTestServer = false;

        /// <summary>M2Share 的 AddUserLog（物品流水日志，进 UserLogs 缓冲）。</summary>
        public static Action<string> AddUserLog = str => TServerMain.AddUserLog(str);

        /// <summary>UsrEngn.UserEngine.GetStdItemWeight。</summary>
        public static Func<ushort, int> GetStdItemWeight = i => UserEngine.GetStdItemWeight(i);

        /// <summary>
        /// itmunit.TItemUnit 的全局实例（svMain 里创建的那个 ItemMan）。
        /// SendAddItem 等用它把升级/鉴定属性叠加到 TStdItem 上。
        /// </summary>
        public static TItemUnit ItemMan = new TItemUnit();

        /// <summary>
        /// RunSock.SendUserSocket（把组好的包发给登录网关）。
        /// 原文 TUserHuman.SendSocket 直接调用全局 RunSocket.SendUserSocket。
        /// </summary>
        public static Action<int, byte[]> SendUserSocket =
            (gate, packet) => RunSocketInstance.SendUserSocket(gate, packet);

        /// <summary>ObjNpc.TMerchant.UserCall（任务 NPC 触发）。</summary>
        public static Action<object, TCreature> QuestNpcUserCall =
            (npc, cret) => (npc as TNormNpc)?.UserCall(cret);

        public static readonly string MSG_CANNOT_PICK = Zh("在一定时间内无法捡拾。");
    }

    /// <summary>
    /// Event.pas 的 TEvent。构造/Close/Run 与各子类见 Envir/Event.cs，
    /// 这里只放字段（partial 拆分）。
    /// </summary>
    /// <summary>M2Share.pas 60：神圣战甲术围栏记录。</summary>
    public class THolySeizeInfo
    {
        public object[] earr = new object[8];
        public TList seizelist;
        public uint OpenTime;
        public uint SeizeTime;
    }

    public partial class TEvent
    {
        private static int _nextId = 1;

        public readonly int Id = _nextId++;   // 原代码用对象指针当 Id
        public byte check;
        public TEnvirnoment PEnvir;
        public int X;
        public int Y;
        public int EventType;
        public int EventParam;
        public uint OpenStartTime;            // 開始時間
        public uint ContinueTime;             // 持續時間
        public uint CloseTime;
        public bool Closed;
        public int Damage;
        public TCreature OwnCret;
        public uint runstart;
        public uint runtick;
        public bool Visible;                  // 原 FVisible
        public bool Active;
    }

    /// <summary>结构体的二进制读写（等价 Move/FileRead）。</summary>
    public static class StructIO
    {
        /// <summary>把字节缓冲的一段按 blittable 结构读出来。</summary>
        public static T BytesToStruct<T>(byte[] buf, int offset) where T : struct
        {
            return System.Runtime.InteropServices.MemoryMarshal.Read<T>(
                new ReadOnlySpan<byte>(buf, offset, System.Runtime.CompilerServices.Unsafe.SizeOf<T>()));
        }

        public static bool Read<T>(System.IO.Stream s, out T value) where T : struct
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            int n = s.Read(buf, 0, size);
            if (n != size) { value = default; return false; }
            value = System.Runtime.InteropServices.MemoryMarshal.Read<T>(buf);
            return true;
        }

        public static void Write<T>(System.IO.Stream s, in T value) where T : struct
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            System.Runtime.InteropServices.MemoryMarshal.Write(buf, in value);
            s.Write(buf, 0, size);
        }

        public static T[] ReadArray<T>(System.IO.Stream s, int count) where T : struct
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            byte[] buf = new byte[size * count];
            int read = 0;
            while (read < buf.Length)
            {
                int n = s.Read(buf, read, buf.Length - read);
                if (n <= 0) break;
                read += n;
            }
            T[] arr = new T[count];
            int avail = read / size;
            for (int i = 0; i < avail; i++)
                arr[i] = System.Runtime.InteropServices.MemoryMarshal.Read<T>(buf.AsSpan(i * size));
            return arr;
        }
    }
}
