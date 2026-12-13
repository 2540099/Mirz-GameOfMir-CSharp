using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 6019-6104：队伍（组队）。
    /// 【事实】Delphi 里队伍由队长对象本身承载：GroupOwner 指向队长，
    /// 队员表 GroupMembers 是 TStringList，Objects[i] 存 TCreature。
    /// </summary>
    public partial class TCreature
    {
        // ObjBase.pas 6080 / 6085 / 6099（cp950 原字节）
        private static readonly string G_JOIN =
            Globals.Zh("加入队伍。");
        private static readonly string G_LEAVE =
            Globals.Zh("退出队伍。");
        private static readonly string G_OWNER_ONLY =
            Globals.Zh("如果您想退出，请使用组队的删除键。");

        // ------------------------------------------------------------------
        // CheckGroupValid（6037）
        // ------------------------------------------------------------------
        public bool CheckGroupValid()
        {
            if (GroupMembers.Count <= 1)
            {
                GroupMsg(G_OWNER_ONLY);
                GroupMembers.Clear();
                GroupOwner = null;
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------
        // DelGroupMember（6049）
        // ------------------------------------------------------------------
        public void DelGroupMember(TCreature who)
        {
            if (!ReferenceEquals(GroupOwner, who))
            {
                for (int i = 0; i < GroupMembers.Count; i++)
                {
                    var cret = (TCreature)GroupMembers.Objects[i];
                    if (ReferenceEquals(cret, who))
                    {
                        who.LeaveGroup();
                        GroupMembers.Delete(i);
                        break;
                    }
                }
            }
            else
            {
                // 队长自己退队：全队解散
                for (int i = GroupMembers.Count - 1; i >= 0; i--)
                {
                    ((TCreature)GroupMembers.Objects[i]).LeaveGroup();
                    GroupMembers.Delete(i);
                }
            }
        }

        // ------------------------------------------------------------------
        // RefreshGroupMembers（13791）：把成员名单广播给每个队员
        // ------------------------------------------------------------------
        public void RefreshGroupMembers()
        {
            string data = "";
            for (int i = 0; i < GroupMembers.Count; i++)
                data = data + ((TCreature)GroupMembers.Objects[i]).UserName.Value + "/";

            for (int i = 0; i < GroupMembers.Count; i++)
                ((TUserHuman)GroupMembers.Objects[i]).SendDefMessage(SM_GROUPMEMBERS, 0, 0, 0, 0, data);
        }

        // ------------------------------------------------------------------
        // EnterGroup（6077）
        // ------------------------------------------------------------------
        public void EnterGroup(TCreature gowner)
        {
            GroupOwner = gowner;
            GroupMsg(UserName.Value + G_JOIN);
        }

        // ------------------------------------------------------------------
        // LeaveGroup（6083）
        // ------------------------------------------------------------------
        public void LeaveGroup()
        {
            GroupMsg(UserName.Value + G_LEAVE);
            GroupOwner = null;
            SendMsg(this, RM_GROUPCANCEL, 0, 0, 0, 0, "");
        }

        // ==================================================================
        // 客户端入口（ObjBase.pas 13810 / 13847 / 13902）
        // ==================================================================

        /// <summary>ServerGetCreateGroup（13810）</summary>
        public void ServerGetCreateGroup(string withwho)
        {
            var who = Globals.UserEngine.GetUserHuman(withwho);

            if (GroupOwner != null) { SendGroupDef(SM_CREATEGROUP_FAIL, -1, 0, 0, 0, ""); return; }
            if (who == null || ReferenceEquals(who, this)) { SendGroupDef(SM_CREATEGROUP_FAIL, -2, 0, 0, 0, ""); return; }
            if (!((TUserHuman)this).LoginSign || !who.LoginSign) { SendGroupDef(SM_CREATEGROUP_FAIL, -2, 0, 0, 0, ""); return; }
            if (who.GroupOwner != null) { SendGroupDef(SM_CREATEGROUP_FAIL, -3, 0, 0, 0, ""); return; }
            if (!who.AllowGroup) { SendGroupDef(SM_CREATEGROUP_FAIL, -4, 0, 0, 0, ""); return; }

            GroupMembers.Clear();
            GroupMembers.AddObject(UserName.Value, this);
            GroupMembers.AddObject(withwho, who);
            EnterGroup(this);
            who.EnterGroup(this);
            AllowGroup = true;

            SendGroupDef(SM_CREATEGROUP_OK, 0, 0, 0, 0, "");
            RefreshGroupMembers();
        }

        /// <summary>ServerGetAddGroupMember（13847）</summary>
        public void ServerGetAddGroupMember(string withwho)
        {
            var who = Globals.UserEngine.GetUserHuman(withwho);

            if (!ReferenceEquals(GroupOwner, this)) { SendGroupDef(SM_GROUPADDMEM_FAIL, -1, 0, 0, 0, ""); return; }
            if (GroupMembers.Count >= GROUPMAX) { SendGroupDef(SM_GROUPADDMEM_FAIL, -5, 0, 0, 0, ""); return; }
            if (who == null || ReferenceEquals(who, this)) { SendGroupDef(SM_GROUPADDMEM_FAIL, -2, 0, 0, 0, ""); return; }
            if (!((TUserHuman)this).LoginSign || !who.LoginSign) { SendGroupDef(SM_GROUPADDMEM_FAIL, -2, 0, 0, 0, ""); return; }

            // 2003/05/02 重复入队检查（原代码对 nil 成员只打日志）
            for (int i = 0; i < GroupMembers.Count; i++)
            {
                var m = GroupMembers.Objects[i] as TCreature;
                if (m == null) { Globals.MainOutMessage?.Invoke("ERROR: GROUP MEMBER IS NIL"); continue; }
                if (DelphiString.CompareText(m.UserName.Value, who.UserName.Value) == 0)
                { SendGroupDef(SM_GROUPADDMEM_FAIL, -3, 0, 0, 0, ""); return; }
            }

            if (who.GroupOwner != null || !who.LoginSign) { SendGroupDef(SM_GROUPADDMEM_FAIL, -3, 0, 0, 0, ""); return; }
            if (!who.AllowGroup) { SendGroupDef(SM_GROUPADDMEM_FAIL, -4, 0, 0, 0, ""); return; }

            GroupMembers.AddObject(withwho, who);
            who.EnterGroup(this);
            SendGroupDef(SM_GROUPADDMEM_OK, 0, 0, 0, 0, "");
            RefreshGroupMembers();
        }

        /// <summary>ServerGetDelGroupMember（13902）</summary>
        public void ServerGetDelGroupMember(string withwho)
        {
            var who = Globals.UserEngine.GetUserHuman(withwho);

            if (!ReferenceEquals(GroupOwner, this)) { SendGroupDef(SM_GROUPDELMEM_FAIL, -1, 0, 0, 0, ""); return; }
            if (who == null) { SendGroupDef(SM_GROUPDELMEM_FAIL, -2, 0, 0, 0, ""); return; }
            if (!IsGroupMember(who)) { SendGroupDef(SM_GROUPDELMEM_FAIL, -3, 0, 0, 0, ""); return; }

            DelGroupMember(who);
            SendGroupDef(SM_GROUPDELMEM_OK, 0, 0, 0, 0, withwho);
        }

        /// <summary>TUserHuman.SendDefMessage 的桥接（组队指令都由 TCreature 发起）。</summary>
        private void SendGroupDef(int msg, int recog, int param, int tag, int series, string s)
            => ((TUserHuman)this).SendDefMessage(msg, recog, param, tag, series, s);

        // ------------------------------------------------------------------
        // DenyGroup（6090）
        // ------------------------------------------------------------------
        public void DenyGroup()
        {
            if (GroupOwner != null)
            {
                if (!ReferenceEquals(GroupOwner, this))
                {
                    GroupOwner.DelGroupMember(this);
                    AllowGroup = false;
                }
                else
                {
                    SysMsg(G_OWNER_ONLY, 0);
                }
            }
            else AllowGroup = false;
        }
    }
}

