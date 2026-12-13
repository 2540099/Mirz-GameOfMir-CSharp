using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// 静态资源库装载器（物品 / 怪物 / 魔法）。
    ///
    /// 移植口径：台湾 BDE HeroDB 直查 Paradox .DB 的路线，在本移植中改由同名 txt
    /// 转储文本装载（..\Mud2\DB\StdItems.txt / Monster.txt / Magic.txt）；掉落表按
    /// 怪物名读 Envir\MonItems\&lt;名&gt;.txt（见 TFrmDB.LoadMonItems）。
    ///
    /// txt 为 Paradox 表的空白（空格 / Tab）分隔转储，列序与台湾 `LocalDB.pas` 的 BDE
    /// `FieldByName` 顺序一一对应；空单元格按 0 处理。
    /// </summary>
    public abstract class TDataMgr
    {
        protected readonly TStringList FInfos = new TStringList();
        protected string FCompareStr = "";

        protected static readonly System.Text.Encoding Gbk =
            System.Text.Encoding.GetEncoding(936);

        /// <summary>Delphi TDataMgr.SetCompareStr。</summary>
        public void SetCompareStr(string compareStr)
        {
            FCompareStr = compareStr;
        }

        /// <summary>Delphi TDataMgr.GetLoadedDataInfos。</summary>
        public TStringList GetLoadedDataInfos() => FInfos;

        /// <summary>装载入口：本地 txt 转储。</summary>
        public bool Load(TList dataList) => LoadFromTxt(dataList);

        /// <summary>本地 txt 转储加载。子类重写。</summary>
        protected virtual bool LoadFromTxt(TList dataList) => false;

        /// <summary>取第 i 列的整数；越界 / 空串 / 非数字均按 0。</summary>
        protected static int ColInt(string[] c, int i)
            => i >= 0 && i < c.Length && int.TryParse(c[i].Trim(), out int v) ? v : 0;
    }

    /// <summary>物品表：..\Mud2\DB\StdItems.txt。</summary>
    public sealed class TItemMgr : TDataMgr
    {
        /// <summary>
        /// 读 StdItems.txt（空白分隔，BDE 列序）：
        /// Idx, NAME, StdMode, Shape, Weight, AniCount, Source, Reserved, Looks,
        /// DuraMax, Ac/Ac2, Mac/MAc2, Dc/Dc2, Mc/Mc2, Sc/Sc2, Need, NeedLevel, Price, Stock。
        /// </summary>
        protected override bool LoadFromTxt(TList dataList)
        {
            string path = Path.Combine("..", "Mud2", "DB", "StdItems.txt");
            if (!File.Exists(Compat.Ansi.RealPath(path))) { Globals.MainOutMessage("[TItemMgr] 缺少 " + path); return false; }
            string[] lines = File.ReadAllLines(path, Gbk);
            int idx = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;
                string[] c = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (c.Length < 2) continue;

                var it = new TStdItem
                {
                    StdMode = (byte)ColInt(c, 2),
                    Shape = (byte)ColInt(c, 3),
                    Weight = (byte)ColInt(c, 4),
                    AniCount = (byte)ColInt(c, 5),
                    SpecialPwr = (sbyte)ColInt(c, 6),
                    ItemDesc = (byte)ColInt(c, 7),
                    Looks = (ushort)ColInt(c, 8),
                    DuraMax = (ushort)ColInt(c, 9),
                    AC = MakeWord((byte)ColInt(c, 10), (byte)ColInt(c, 11)),
                    MAC = MakeWord((byte)ColInt(c, 12), (byte)ColInt(c, 13)),
                    DC = MakeWord((byte)ColInt(c, 14), (byte)ColInt(c, 15)),
                    MC = MakeWord((byte)ColInt(c, 16), (byte)ColInt(c, 17)),
                    SC = MakeWord((byte)ColInt(c, 18), (byte)ColInt(c, 19)),
                    Need = (byte)ColInt(c, 20),
                    NeedLevel = (byte)ColInt(c, 21),
                    Price = ColInt(c, 22),
                    Stock = ColInt(c, 23),
                };
                it.Name.Value = Compat.Ansi.UiToString(c[1]);
                dataList.Add(it);
                idx++;
            }
            FInfos.Clear();
            FInfos.Add("StdItems.txt Load. Count Is " + idx);
            Globals.MainOutMessage("[TItemMgr] 从 txt 加载 " + idx + " 条物品");
            return idx > 0;
        }
    }

    /// <summary>怪物表：..\Mud2\DB\Monster.txt。</summary>
    public sealed class TMonsterMgr : TDataMgr
    {
        /// <summary>
        /// 读 Monster.txt（空白分隔，.DB 物理字段序）：
        /// NAME, Race, RaceImg, Appr, Lvl, Undead, CoolEye, HP, MP, AC, MAC, DC,
        /// DCMAX, MC, SC, SPEED, HIT, WALK_SPD, WalkStep, WalkWait, ATTACK_SPD, Exp。
        /// 字段顺序以 Monster.DB 头部字段目录为准（Exp 在末列）。
        /// </summary>
        protected override bool LoadFromTxt(TList dataList)
        {
            string path = Path.Combine("..", "Mud2", "DB", "Monster.txt");
            if (!File.Exists(Compat.Ansi.RealPath(path))) { Globals.MainOutMessage("[TMonsterMgr] 缺少 " + path); return false; }
            string[] lines = File.ReadAllLines(path, Gbk);
            int idx = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;
                string[] c = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (c.Length < 2) continue;

                var pm = new TMonsterInfo
                {
                    Race = (byte)ColInt(c, 1),
                    RaceImg = (byte)ColInt(c, 2),
                    Appr = (ushort)ColInt(c, 3),
                    Level = (byte)ColInt(c, 4),
                    LifeAttrib = (byte)ColInt(c, 5),
                    CoolEye = (byte)ColInt(c, 6),
                    HP = (ushort)ColInt(c, 7),
                    MP = (ushort)ColInt(c, 8),
                    AC = (byte)ColInt(c, 9),
                    MAC = (byte)ColInt(c, 10),
                    DC = (byte)ColInt(c, 11),
                    MaxDC = (byte)ColInt(c, 12),
                    MC = (byte)ColInt(c, 13),
                    SC = (byte)ColInt(c, 14),
                    Speed = (byte)ColInt(c, 15),
                    Hit = (byte)ColInt(c, 16),
                    WalkSpeed = (ushort)Math.Max(200, ColInt(c, 17)),
                    WalkStep = (ushort)Math.Max(1, ColInt(c, 18)),
                    WalkWait = (ushort)ColInt(c, 19),
                    AttackSpeed = (ushort)ColInt(c, 20),
                    Exp = (ushort)ColInt(c, 21),
                };
                pm.Name.Value = Compat.Ansi.UiToString(c[0]);
                dataList.Add(pm);
                idx++;
            }
            FInfos.Clear();
            FInfos.Add("Monster.txt Load. Count Is " + idx);
            Globals.MainOutMessage("[TMonsterMgr] 从 txt 加载 " + idx + " 条怪物");
            return idx > 0;
        }
    }

    /// <summary>魔法表：..\Mud2\DB\Magic.txt。</summary>
    public sealed class TMagicMgr : TDataMgr
    {
        /// <summary>
        /// 读 Magic.txt（空白分隔，Magic.DB 表结构列序，与 DB 网格一致）：
        /// MagID, MagName, EffectType, Effect, Spell, Power, MaxPower, DefSpell,
        /// DefPower, DefMaxPower, Job, NeedL1, L1Train, NeedL2, L2Train, NeedL3,
        /// L3Train, Delay, Descr。
        /// </summary>
        protected override bool LoadFromTxt(TList dataList)
        {
            string path = Path.Combine("..", "Mud2", "DB", "Magic.txt");
            if (!File.Exists(Compat.Ansi.RealPath(path))) { Globals.MainOutMessage("[TMagicMgr] 缺少 " + path); return false; }
            string[] lines = File.ReadAllLines(path, Gbk);
            int idx = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;
                string[] c = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (c.Length < 2) continue;

                int magicId = ColInt(c, 0);
                var pm = new TDefMagic
                {
                    MagicId = (ushort)magicId,
                    EffectType = (byte)ColInt(c, 2),
                    Effect = (byte)ColInt(c, 3),
                    Spell = (ushort)ColInt(c, 4),
                    MinPower = (ushort)ColInt(c, 5),
                    MaxPower = (ushort)ColInt(c, 6),
                    DefSpell = (byte)ColInt(c, 7),
                    DefMinPower = (byte)ColInt(c, 8),
                    DefMaxPower = (byte)ColInt(c, 9),
                    Job = (byte)ColInt(c, 10),
                    NeedLevel0 = (byte)ColInt(c, 11),
                    MaxTrain0 = ColInt(c, 12),
                    NeedLevel1 = (byte)ColInt(c, 13),
                    MaxTrain1 = ColInt(c, 14),
                    NeedLevel2 = (byte)ColInt(c, 15),
                    MaxTrain2 = ColInt(c, 16),
                    MaxTrainLevel = 3,
                    DelayTime = ColInt(c, 17) * 10,
                };
                // 对齐 LocalDB.pas：NeedLevel[3] := NeedL3；MaxTrain[3] := MaxTrain[2]。
                pm.NeedLevel3 = pm.NeedLevel2;
                pm.MaxTrain3 = pm.MaxTrain2;

                // 客户端路径修正：剑术类技能（开关型半月/烈火、冲撞等）必须 EffectType=0
                // 才走剑术路径；现场这些 id 的原值本就是 0，覆盖为幂等。
                if (magicId == 3 || magicId == 4 || magicId == 7 || magicId == 12 ||
                    magicId == 25 || magicId == 26 || magicId == 27)
                    pm.EffectType = 0;

                pm.MagicName.Value = Compat.Ansi.UiToString(c[1]);
                dataList.Add(pm);
                idx++;
            }
            FInfos.Clear();
            FInfos.Add("Magic.txt Load. Count Is " + idx);
            Globals.MainOutMessage("[TMagicMgr] 从 txt 加载 " + idx + " 条魔法");
            return idx > 0;
        }
    }
}
