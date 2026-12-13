using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TCreature
    {
        /// <summary>
        /// ObjBase.pas 3889-3965：GetThisCharColor —— 计算 cret 在「我（self）」眼中的名字颜色。
        /// 玩家：非法攻击 47 / 敌对 69 / 同盟或同会 180 / 攻城混战 221；
        /// 怪物：奴隶等级色表 / 疯狂 249 / 神圣战甲术 125。
        /// </summary>
        private static readonly byte[] SlaveColors = { 255, 254, 147, 154, 229, 168, 180, 252 };

        public byte GetThisCharColor(TCreature cret)
        {
            byte Result = cret.MyColor();

            if (cret.RaceServer == RC_USERHUMAN)
            {
                if (PKLevel() < 2)
                {
                    if (cret.BoIllegalAttack)
                        Result = 47;

                    int relat = GetGuildRelation(this, cret);
                    switch (relat)
                    {
                        case 1:
                        case 3:
                            Result = 180;   // 同会 / 同盟
                            break;
                        case 2:
                            Result = 69;    // 敌对
                            break;
                    }

                    // 【推断】原文假定 cret.PEnvir 非空
                    if (cret.PEnvir != null && cret.PEnvir.Fight3Zone)
                    {
                        if (ReferenceEquals(MyGuild, cret.MyGuild))
                            Result = 180;
                        else
                            Result = 69;
                    }
                }

                // 沙巴克攻城
                if (Globals.UserCastle.BoCastleUnderAttack)
                {
                    if (BoInFreePKArea && cret.BoInFreePKArea)
                    {
                        Result = 221;
                        BoGuildWarArea = true;

                        bool CheckAllyGuild;
                        if (Globals.UserCastle.OwnerGuild != null && MyGuild != null)
                            CheckAllyGuild = Globals.UserCastle.OwnerGuild.IsAllyGuild((TGuild)MyGuild);
                        else
                            CheckAllyGuild = false;

                        if (Globals.UserCastle.IsOurCastle(MyGuild as TGuild) || CheckAllyGuild)
                        {
                            // 我方（或盟友）是城主
                            if (ReferenceEquals(MyGuild, cret.MyGuild) ||
                                ((TGuild)MyGuild).IsAllyGuild(cret.MyGuild as TGuild))
                                Result = 180;
                            else if (Globals.UserCastle.IsRushCastleGuild(cret.MyGuild as TGuild))
                                Result = 69;
                        }
                        else
                        {
                            // 我方是攻方
                            if (Globals.UserCastle.IsRushCastleGuild(MyGuild as TGuild))
                            {
                                if (ReferenceEquals(MyGuild, cret.MyGuild) ||
                                    ((TGuild)MyGuild).IsAllyGuild(cret.MyGuild as TGuild))
                                {
                                    Result = 180;
                                }
                                else
                                {
                                    if (Globals.UserCastle.IsCastleMember(cret as TUserHuman))
                                        Result = 69;
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                // byte 天然满足 [0..7]
                if (cret.SlaveExpLevel <= 7)
                    Result = SlaveColors[cret.SlaveExpLevel];
                if (cret.BoCrazyMode) Result = 249;    // red
                if (cret.BoHolySeize) Result = 125;
            }

            return Result;
        }
    }
}
