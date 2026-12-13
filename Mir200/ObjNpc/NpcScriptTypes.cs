using System;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// ObjNpc.pas 36-84：NPC 脚本（Sayings）的数据模型。
    ///
    /// 【事实】Delphi 里这些 record 一律以指针（PT*）形式存进 TList 并就地修改，
    /// 因此 C# 侧用引用类型（class）表达，不能是 struct。
    /// </summary>
    /// <summary>
    /// ObjNpc.pas 23：武器升级包访（TUpgradeInfo）。
    /// 【事实】原文以 PTUpgradeInfo 指针存入 UpgradingList 并就地修改，
    /// 因此 C# 用引用类型（class）。
    /// DB 布局（LocalDB.pas 2138/2167 的 sizeof(TUpgradeInfo)）为 Delphi 默认对齐：
    ///   UserName[15] + uitem(40, packed) + 4×byte + TDateTime(8) + longword = 80 字节。
    /// </summary>
    public class TUpgradeInfo
    {
        public Compat.ShortString14 UserName;
        public TUserItem uitem;          // 见 Mir200.Common.Grobal2.TUserItem
        public byte updc;
        public byte upsc;
        public byte upmc;
        public byte durapoint;
        public double readydate;         // TDateTime（OADate）
        public uint readycount;
    }

    public class TQuestRequire
    {
        public int RandomCount;
        public ushort CheckIndex;
        public byte CheckValue;     // 0 / 1
    }

    public class TQuestActionInfo
    {
        public int ActIdent;
        public string ActParam = "";
        public int ActParamVal;
        public string ActTag = "";
        public int ActTagVal;
        public string ActExtra = "";
        public int ActExtraVal;
    }

    public class TQuestConditionInfo
    {
        public int IfIdent;
        public string IfParam = "";
        public int IfParamVal;
        public string IfTag = "";
        public int IfTagVal;
    }

    public class TSayingProcedure
    {
        public TList ConditionList;          // of TQuestConditionInfo
        public TList ActionList;             // of TQuestActionInfo
        public string Saying = "";
        public TList ElseActionList;         // of TQuestActionInfo
        public string ElseSaying = "";
        public TStringList AvailableCommands;
    }

    public class TSayingRecord
    {
        public string Title = "";
        public TList Procs;                  // of TSayingProcedure
    }

    public class TQuestRecord
    {
        public const int MAXREQUIRE = 10;

        public bool BoRequire;
        public int LocalNumber;
        public TQuestRequire[] QuestRequireArr;
        public TList SayingList;             // of TSayingRecord

        public TQuestRecord()
        {
            // Delphi 是 array[0..MAXREQUIRE-1] of TQuestRequire（值数组），
            // 这里必须逐项建对象，不能留 null。
            QuestRequireArr = new TQuestRequire[MAXREQUIRE];
            for (int i = 0; i < MAXREQUIRE; i++)
                QuestRequireArr[i] = new TQuestRequire();
            SayingList = new TList();
        }
    }
}
