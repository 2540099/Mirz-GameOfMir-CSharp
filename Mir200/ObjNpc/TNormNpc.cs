using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 87：NPC 基类。
    /// 本轮只移植「字段 + Create + UserCall/UserSelect + NpcSay」这几个确定无依赖的部分；
    /// `Sayings` 脚本引擎（LoadNpcInfos / CheckNpcSayCommand / UserSelect 的实际逻辑）留给下一轮。
    /// </summary>
    public partial class TNormNpc : TAnimal
    {
        public byte NpcFace;
        public TList Sayings;              // list of TQuestRecord（由 TFrmDB.LoadNpcDef 填充）
        public string DefineDirectory = "";
        public bool BoInvisible;
        public bool BoUseMapFileName;
        public string NpcBaseDir = "";

        public bool CanSell;
        public bool CanBuy;
        public bool CanStorage;
        public bool CanGetBack;
        public bool CanRepair;
        public bool CanMakeDrug;
        public bool CanUpgrade;

        // ---- ObjNpc.pas 13-16 的单元级常量（GUILDWARFEE 见 TNormNpc.Saying.cs）----
        public const int CASTLEMAINDOORREPAREGOLD = 2000000;
        public const int CASTLECOREWALLREPAREGOLD = 500000;
        public const int CASTLEARCHEREMPLOYFEE = 300000;
        public const int CASTLEGUARDEMPLOYFEE = 300000;

        // ------------------------------------------------------------------
        // Create（ObjNpc.pas 228）
        // ------------------------------------------------------------------
        public TNormNpc()
        {
            NeverDie = true;
            RaceServer = RC_NPC;
            Light = 2;
            AntiPoison = 99;
            Sayings = new TList();
            StickMode = true;
            DefineDirectory = "";
            BoInvisible = false;
            BoUseMapFileName = true;

            CanSell = false;
            CanBuy = false;
            CanStorage = false;
            CanGetBack = false;
            CanRepair = false;
            CanMakeDrug = false;
            CanUpgrade = false;
        }

        // ------------------------------------------------------------------
        // UserCall / UserSelect（1684 / 1687）
        // 【事实】基类**两个都是空实现**，真正的行为都在子类（TMerchant 等）里重写
        // ------------------------------------------------------------------
        public virtual void UserCall(TCreature caller)
        {
        }

        public virtual void UserSelect(TCreature whocret, string selstr)
        {
        }

        // ------------------------------------------------------------------
        // ChangeNpcSayTag（335）：只替换**第一次**出现的 orgstr
        // 【事实】pos 返回 1 基下标；找不到（n<=0）原样返回
        // ------------------------------------------------------------------
        public string ChangeNpcSayTag(string src, string orgstr, string chstr)
        {
            int n = src.IndexOf(orgstr, StringComparison.Ordinal) + 1;   // 转成 1 基，与 pos 一致
            if (n > 0)
            {
                string src1 = src.Substring(0, n - 1);
                string src2 = src.Substring(n - 1 + orgstr.Length);
                return src1 + chstr + src2;
            }
            return src;
        }

        // ------------------------------------------------------------------
        // ClearNpcInfos（1637）：释放整棵脚本树
        // 【事实】Delphi 是逐层 Dispose；C# 交给 GC，把列表清空即可
        // ------------------------------------------------------------------
        public void ClearNpcInfos()
        {
            for (int i = 0; i < Sayings.Count; i++)
            {
                var pqr = (TQuestRecord)Sayings[i];
                if (pqr.SayingList == null) continue;

                for (int j = 0; j < pqr.SayingList.Count; j++)
                {
                    var psay = (TSayingRecord)pqr.SayingList[j];
                    if (psay.Procs == null) continue;

                    for (int k = 0; k < psay.Procs.Count; k++)
                    {
                        var proc = (TSayingProcedure)psay.Procs[k];
                        proc.ConditionList?.Clear();
                        proc.ActionList?.Clear();
                        proc.ElseActionList?.Clear();
                        proc.AvailableCommands?.Clear();
                    }
                    psay.Procs.Clear();
                }
                pqr.SayingList.Clear();
            }
            Sayings.Clear();
        }

        // ------------------------------------------------------------------
        // LoadNpcInfos（1672）：按地图名/脚本目录加载 NPC 脚本
        // 实际解析在 LocalDB（FrmDB.LoadNpcDef，见 Forms/TFrmDB.Script.cs），经 Globals.LoadNpcDef 转发
        // ------------------------------------------------------------------
        public const string NPCDEFDIR = "Npc_def\\";

        public void LoadNpcInfos()
        {
            if (BoUseMapFileName)
            {
                NpcBaseDir = NPCDEFDIR;
                Globals.LoadNpcDef(this, DefineDirectory, UserName.Value + "-" + MapName.Value);
            }
            else
            {
                NpcBaseDir = DefineDirectory;
                Globals.LoadNpcDef(this, DefineDirectory, UserName.Value);
            }
        }

        /// <summary>
        /// ActivateNpcUtilitys（291）：脚本里出现哪些 `@命令`，就打开对应的菜单开关。
        /// 【事实】用 LowerCase 后做子串判断，大小写不敏感。
        /// </summary>
        public void ActivateNpcUtilitys(string saystr)
        {
            string lwstr = DelphiString.LowerCase(saystr);
            if (lwstr.IndexOf("@buy", StringComparison.Ordinal) >= 0) CanBuy = true;
            if (lwstr.IndexOf("@sell", StringComparison.Ordinal) >= 0) CanSell = true;
            if (lwstr.IndexOf("@storage", StringComparison.Ordinal) >= 0) CanStorage = true;
            if (lwstr.IndexOf("@getback", StringComparison.Ordinal) >= 0) CanGetBack = true;
            if (lwstr.IndexOf("@repair", StringComparison.Ordinal) >= 0) CanRepair = true;
            if (lwstr.IndexOf("@makedrug", StringComparison.Ordinal) >= 0) CanMakeDrug = true;
            if (lwstr.IndexOf("@upgradenow", StringComparison.Ordinal) >= 0) CanUpgrade = true;
        }

        // ------------------------------------------------------------------
        // NpcSay（329）：把 '\' 换成 #$A（换行），拼上 NPC 名字后发给玩家
        // ------------------------------------------------------------------
        public void NpcSay(TCreature target, string str)
        {
            str = ReplaceChar(str, '\\', (char)0x0A);
            target.SendMsg(this, RM_MERCHANTSAY, 0, 0, 0, 0, UserName.Value + "/" + str);
        }
    }
}
