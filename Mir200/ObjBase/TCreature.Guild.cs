using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// ObjBase.pas 3846-3865、3964-3985、3987-3993：行会战相关的三个判定。
    /// </summary>
    public partial class TCreature
    {
        /// <summary>
        /// InGuildWarSafeZone（3846）：地图本身是安全区，或距离任一安全区中心（±60 格）以内。
        /// StartPoints.Objects[i] 存 MakeLong(x, y)。
        /// </summary>
        public bool InGuildWarSafeZone()
        {
            bool Result = PEnvir.LawFull;
            if (!Result)
            {
                for (int i = 0; i < Globals.StartPoints.Count; i++)
                {
                    string map = Globals.StartPoints[i];
                    int packed = Globals.StartPoints.Objects[i] is int v ? v : 0;
                    int sx = LoWord(packed);
                    int sy = HiWord(packed);
                    if (map == PEnvir.MapName && Math.Abs(CX - sx) <= 60 && Math.Abs(CY - sy) <= 60)
                    {
                        Result = true;
                        break;
                    }
                }
            }
            return Result;
        }

        /// <summary>
        /// GetGuildRelation（3964）：0 无关系 / 1 同会 / 2 敌对 / 3 同盟。
        /// 【原文】只要己方有敌对行会就把 this.BoGuildWarArea 置 TRUE（即使随后判定为 0/1/3）。
        /// </summary>
        public int GetGuildRelation(TCreature onecret, TCreature twocret)
        {
            int Result = 0;
            BoGuildWarArea = false;
            if (onecret.MyGuild != null && twocret.MyGuild != null)
            {
                if (onecret.InGuildWarSafeZone() || twocret.InGuildWarSafeZone())
                {
                    Result = 0;
                }
                else
                {
                    var og = (TGuild)onecret.MyGuild;
                    var tg = (TGuild)twocret.MyGuild;
                    if (og.KillGuilds.Count > 0)
                    {
                        BoGuildWarArea = true;
                        if (og.IsHostileGuild(tg) && tg.IsHostileGuild(og))
                            Result = 2;
                        if (ReferenceEquals(og, tg))
                            Result = 1;
                        if (og.IsAllyGuild(tg) && tg.IsAllyGuild(og))
                            Result = 3;
                    }
                }
            }
            return Result;
        }

        /// <summary>IsGuildMaster（3987）：有行会且 GuildRank = 1。</summary>
        public bool IsGuildMaster()
        {
            return MyGuild != null && GuildRank == 1;
        }
    }
}
