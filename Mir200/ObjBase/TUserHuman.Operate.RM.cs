using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// Operate 的 RM_* 分支（ObjBase.pas 12280-12990）：把服务端消息组装成客户端包。
    ///
    /// 已实现：登录/换图（RM_LOGON/RM_CHANGEMAP → SendLogon/SendAreaState/GetQueryUserName，
    /// 见 TUserHuman.Login.cs）、外观/移动/攻击/魔法/伤害/死亡/聊天/物品显示/属性/持久/光源。
    /// 其余 RM_* 落入 default → `base.RunMsg(msg)`（对应原文的 `inherited RunMsg`）。
    /// </summary>
    public partial class TUserHuman
    {
        /// <summary>把 msg.sender 取成 TCreature（Delphi 里它是 TObject 指针）。</summary>
        // RM_DELITEMS 用整数指针携带 TStringList；这里做一个最小注册表。
        private static readonly System.Collections.Generic.Dictionary<int, TStringList> _delLists =
            new System.Collections.Generic.Dictionary<int, TStringList>();
        private static int _nextDelListId = 1;

        /// <summary>登记一个待发送的删除列表，返回可放进 lParam1 的 id。</summary>
        public static int RegisterDelItemsList(TStringList list)
        {
            int id = _nextDelListId++;
            lock (_delLists) _delLists[id] = list;
            return id;
        }

        private static TStringList FromIdDel(int id)
        {
            lock (_delLists)
                return _delLists.TryGetValue(id, out var l) ? l : new TStringList();
        }

        private static TCreature SenderOf(TMessageInfo msg) => msg.sender as TCreature;

        /// <summary>名字颜色：GetThisCharColor 见 TCreature.CharColor.cs；钩子为空时回退 MyColor。</summary>
        private int CharColorOf(TCreature c)
            => Globals.GetThisCharColor != null ? Globals.GetThisCharColor(this, c) : c.MyColor();

        private void DispatchServerMessage(TMessageInfo msg)
        {
            TCreature sd = SenderOf(msg);

            switch (msg.Ident)
            {
                // ---------------- 外观 / 移动 ----------------
                case RM_TURN:
                case RM_PUSH:
                case RM_RUSH:
                case RM_RUSHKUNG:
                    if (!ReferenceEquals(sd, this) ||
                        msg.Ident == RM_PUSH || msg.Ident == RM_RUSH || msg.Ident == RM_RUSHKUNG)
                    {
                        ushort series = MakeWord((byte)msg.wParam, (byte)(sd?.Light ?? 0));
                        switch (msg.Ident)
                        {
                            case RM_PUSH:
                                Def = MakeDefaultMsg((ushort)SM_BACKSTEP, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series);
                                break;
                            case RM_RUSH:
                                Def = MakeDefaultMsg((ushort)SM_RUSH, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series);
                                break;
                            case RM_RUSHKUNG:
                                Def = MakeDefaultMsg((ushort)SM_RUSHKUNG, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series);
                                break;
                            default:
                                Def = MakeDefaultMsg((ushort)SM_TURN, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series);
                                break;
                        }

                        var cdesc = new TCharDesc
                        {
                            Feature = sd.GetRelFeature(this),
                            Status = sd.CharStatus,
                        };
                        // 台湾原版：先用 EncodeBuffer 编码 TCharDesc
                        byte[] cdescBytes = ToRecordBytes(in cdesc);
                        string str = EDCode.EncodeBuffer(cdescBytes, cdescBytes.Length);

                        if (msg.description != "")
                        {
                            int n = CharColorOf(sd);
                            str = str + EDCode.EncodeString(msg.description + "/" + DelphiString.IntToStr(n));
                        }
                        SendSocket(Def, str);
                    }
                    break;

                case RM_WALK:
                case RM_RUN:
                    if (!ReferenceEquals(sd, this))
                    {
                        ushort series = MakeWord((byte)msg.wParam, (byte)(sd?.Light ?? 0));
                        Def = MakeDefaultMsg((ushort)(msg.Ident == RM_WALK ? SM_WALK : SM_RUN),
                                             TCreature.ObjIdOf(sd),
                                             (ushort)msg.lParam1, (ushort)msg.lParam2, series);
                        var cdesc = new TCharDesc
                        {
                            Feature = sd.GetRelFeature(this),
                            Status = sd.CharStatus,
                        };
                        // 台湾原版：先用 EncodeBuffer 编码 TCharDesc
                        byte[] cdescBytes = ToRecordBytes(in cdesc);
                        string encodedCdesc = EDCode.EncodeBuffer(cdescBytes, cdescBytes.Length);
                        SendSocket(Def, encodedCdesc);
                    }
                    break;

                case RM_BUTCH:
                case RM_HIT:
                case RM_POWERHIT:
                case RM_LONGHIT:
                case RM_WIDEHIT:
                case RM_CROSSHIT:
                case RM_BIGHIT:
                case RM_FIREHIT:
                    if (!ReferenceEquals(sd, this))
                    {
                        int ident = msg.Ident switch
                        {
                            RM_BUTCH => SM_BUTCH,
                            RM_HIT => SM_HIT,
                            RM_POWERHIT => SM_POWERHIT,
                            RM_LONGHIT => SM_LONGHIT,
                            RM_WIDEHIT => SM_WIDEHIT,
                            RM_CROSSHIT => SM_CROSSHIT,
                            RM_BIGHIT => SM_BIGHIT,
                            _ => SM_FIREHIT,
                        };
                        Def = MakeDefaultMsg((ushort)ident, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                        SendSocket(Def, "");
                    }
                    break;

                case RM_HEAVYHIT:
                    if (!ReferenceEquals(sd, this))
                    {
                        Def = MakeDefaultMsg((ushort)SM_HEAVYHIT, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                        SendSocket(Def, msg.description);
                    }
                    break;

                case RM_SPELL:
                    if (!ReferenceEquals(sd, this))
                    {
                        Def = MakeDefaultMsg((ushort)SM_SPELL, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                        SendSocket(Def, DelphiString.IntToStr(msg.lParam3));
                    }
                    break;

                case RM_MAGICFIRE:
                    Def = MakeDefaultMsg((ushort)SM_MAGICFIRE, TCreature.ObjIdOf(sd), (ushort)LoWord(msg.lParam2), (ushort)HiWord(msg.lParam2), (ushort)msg.lParam1);
                    SendSocket(Def, Lat1(ToRecordBytes(in msg.lParam3)));
                    break;

                case RM_MAGICFIRE_FAIL:
                    SendDefMessage(SM_MAGICFIRE_FAIL, TCreature.ObjIdOf(sd), 0, 0, 0, "");
                    break;

                // ---------------- 伤害 ----------------
                case RM_STRUCK:
                case RM_STRUCK_MAG:
                    if (msg.wParam > 0)
                    {
                        var hiter = TCreature.FromId(msg.lParam3);

                        if (ReferenceEquals(sd, this))
                        {
                            if (hiter != null)
                            {
                                if (hiter.RaceServer == RC_USERHUMAN)
                                    AddPkHiter(hiter);
                                SetLastHiter(hiter);
                            }
                            if (PKLevel() >= 2)
                                HumStruckTime = GetTickCount();

                            if (Globals.IsOurCastle(this))
                            {
                                if (hiter != null)
                                {
                                    hiter.BoCrimeforCastle = true;
                                    hiter.CrimeforCastleTime = GetTickCount();
                                }
                            }

                            HealthTick = 0;
                            SpellTick = 0;
                            PerHealth--;
                            PerSpell--;
                        }

                        var wl = new TMessageBodyWL();
                        if (sd != null)
                        {
                            Def = MakeDefaultMsg((ushort)SM_STRUCK, TCreature.ObjIdOf(sd),
                                                 sd.WAbil.HP, sd.WAbil.MaxHP, (ushort)msg.wParam);
                            wl.lParam1 = sd.GetRelFeature(this);
                            wl.lParam2 = sd.CharStatus;
                            wl.lTag1 = msg.lParam3;
                        }
                        wl.lTag2 = msg.Ident == RM_STRUCK_MAG ? 1 : 0;
                        SendSocket(Def, Lat1(ToRecordBytes(in wl)));
                    }
                    break;

                // ---------------- 死亡/复活 ----------------
                case RM_DEATH:
                    Def = msg.lParam3 == 1
                        ? MakeDefaultMsg((ushort)SM_NOWDEATH, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam)
                        : MakeDefaultMsg((ushort)SM_DEATH, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                    SendSocket(Def, EncodeCDesc(sd));
                    break;

                case RM_SKELETON:
                    Def = MakeDefaultMsg((ushort)SM_SKELETON, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                    SendSocket(Def, EncodeCDesc(sd));
                    break;

                case RM_ALIVE:
                    Def = MakeDefaultMsg((ushort)SM_ALIVE, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, (ushort)msg.wParam);
                    SendSocket(Def, EncodeCDesc(sd));
                    break;

                case RM_CHANGEFACE:
                    if (msg.lParam1 != 0 && msg.lParam2 != 0)
                    {
                        var target = TCreature.FromId(msg.lParam2);
                        Def = MakeDefaultMsg((ushort)SM_CHANGEFACE, msg.lParam1, (ushort)LoWord(msg.lParam2), (ushort)HiWord(msg.lParam2), 0);
                        SendSocket(Def, EncodeCDesc(target));
                    }
                    break;

                case RM_RECONNECT:
                    SoftClosed = true;
                    SendDefMessage(SM_RECONNECT, 0, 0, 0, 0, msg.description);
                    break;

                case RM_SPACEMOVE_SHOW:
                case RM_SPACEMOVE_SHOW2:
                    {
                        ushort series = MakeWord((byte)msg.wParam, (byte)(sd?.Light ?? 0));
                        Def = msg.Ident == RM_SPACEMOVE_SHOW
                            ? MakeDefaultMsg((ushort)SM_SPACEMOVE_SHOW, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series)
                            : MakeDefaultMsg((ushort)SM_SPACEMOVE_SHOW2, TCreature.ObjIdOf(sd), (ushort)msg.lParam1, (ushort)msg.lParam2, series);

                        var cdesc = new TCharDesc
                        {
                            Feature = sd.GetRelFeature(this),
                            Status = sd.CharStatus,
                        };
                        byte[] cdescBytes = ToRecordBytes(in cdesc);
                        string str = EDCode.EncodeBuffer(cdescBytes, cdescBytes.Length);
                        if (msg.description != "")
                        {
                            int n = CharColorOf(sd);
                            str = str + EDCode.EncodeString(msg.description + "/" + DelphiString.IntToStr(n));
                        }
                        SendSocket(Def, str);
                    }
                    break;

                case RM_SPACEMOVE_HIDE:
                case RM_SPACEMOVE_HIDE2:
                    Def = msg.Ident == RM_SPACEMOVE_HIDE
                        ? MakeDefaultMsg((ushort)SM_SPACEMOVE_HIDE, TCreature.ObjIdOf(sd), 0, 0, 0)
                        : MakeDefaultMsg((ushort)SM_SPACEMOVE_HIDE2, TCreature.ObjIdOf(sd), 0, 0, 0);
                    SendSocket(Def, "");
                    break;

                case RM_DISAPPEAR:
                    Def = MakeDefaultMsg((ushort)SM_DISAPPEAR, TCreature.ObjIdOf(sd), 0, 0, 0);
                    SendSocket(Def, "");
                    break;

                // ---------------- 属性 ----------------
                case RM_ABILITY:
                    Def = MakeDefaultMsg((ushort)SM_ABILITY, Gold, Job, 0, 0);
                    // 手动按黑月源码字节布局序列化 TAbility (40B)
                    using (var ms = new System.IO.MemoryStream(40))
                    using (var bw = new System.IO.BinaryWriter(ms))
                    {
                        bw.Write(WAbil.Level);       // 1
                        bw.Write(WAbil.reserved1);   // 1
                        bw.Write(WAbil.AC);           // 2
                        bw.Write(WAbil.MAC);          // 2
                        bw.Write(WAbil.DC);           // 2
                        bw.Write(WAbil.MC);           // 2
                        bw.Write(WAbil.SC);           // 2
                        bw.Write(WAbil.HP);           // 2
                        bw.Write(WAbil.MP);           // 2
                        bw.Write(WAbil.MaxHP);        // 2
                        bw.Write(WAbil.MaxMP);        // 2
                        bw.Write(WAbil.ExpCount);     // 1
                        bw.Write(WAbil.ExpMaxCount);  // 1
                        bw.Write((ushort)0);          // 2 字节填充
                        bw.Write(WAbil.Exp);          // 4
                        bw.Write(WAbil.MaxExp);       // 4
                        bw.Write(WAbil.Weight);       // 2
                        bw.Write(WAbil.MaxWeight);    // 2
                        bw.Write(WAbil.WearWeight);   // 1
                        bw.Write(WAbil.MaxWearWeight);// 1
                        bw.Write(WAbil.HandWeight);   // 1
                        bw.Write(WAbil.MaxHandWeight);// 1
                        var abilRaw = ms.ToArray();
                        // 台湾原版：先用 EncodeBuffer 编码成 6Bit 字符串
                        string encodedAbil = EDCode.EncodeBuffer(abilRaw, abilRaw.Length);
                        SendSocket(Def, encodedAbil);
                    }
                    break;

                case RM_SUBABILITY:
                    SendDefMessage(SM_SUBABILITY,
                                   MakeLong(MakeWord((byte)AntiMagic, 0), (ushort)0),
                                   MakeWord((byte)AccuracyPoint, (byte)SpeedPoint),
                                   MakeWord((byte)AntiPoison, (byte)PoisonRecover),
                                   MakeWord((byte)HealthRecover, (byte)SpellRecover), "");
                    break;

                case RM_SENDUSEITEMS:
                    SendUseItems();
                    break;

                case RM_SENDMYMAGIC:
                    SendMyMagics();
                    break;

                case RM_MYSTATUS:
                    SendDefMessage(SM_MYSTATUS, 0, GetHungryState(), 0, 0, "");
                    break;

                case RM_ADJUST_BONUS:
                    ServerSendAdjustBonus();
                    break;

                case RM_HEALTHSPELLCHANGED:
                    Def = MakeDefaultMsg((ushort)SM_HEALTHSPELLCHANGED, TCreature.ObjIdOf(sd),
                                         (ushort)(sd?.WAbil.HP ?? 0), (ushort)(sd?.WAbil.MP ?? 0), (ushort)(sd?.WAbil.MaxHP ?? 0));
                    SendSocket(Def, "");
                    break;

                // ObjBase.pas 12728-12747：血条开/关/临时血条 RM → SM 转发
                case RM_OPENHEALTH:
                    Globals.MainOutMessage($"[DBG-HEALTH] fwd {(sd == null ? "null" : sd.UserName.Value)} HP={sd?.WAbil.HP} MaxHP={sd?.WAbil.MaxHP}");
                    SendDefMessage(SM_OPENHEALTH, TCreature.ObjIdOf(sd),
                                   sd?.WAbil.HP ?? 0, sd?.WAbil.MaxHP ?? 0, 0, "");
                    break;

                case RM_CLOSEHEALTH:
                    SendDefMessage(SM_CLOSEHEALTH, TCreature.ObjIdOf(sd), 0, 0, 0, "");
                    break;

                case RM_INSTANCEHEALGUAGE:
                    SendDefMessage(SM_INSTANCEHEALGUAGE, TCreature.ObjIdOf(sd),
                                   sd?.WAbil.HP ?? 0, sd?.WAbil.MaxHP ?? 0, 0, "");
                    break;

                case RM_MOVEFAIL:
                    Def = MakeDefaultMsg((ushort)SM_MOVEFAIL, TCreature.ObjIdOf(this), (ushort)CX, (ushort)CY, Dir);
                    SendSocket(Def, EncodeCDesc(this));
                    break;

                case RM_CHANGENAMECOLOR:
                    SendDefMessage(SM_CHANGENAMECOLOR, TCreature.ObjIdOf(sd), CharColorOf(sd), 0, 0, "");
                    break;

                case RM_USERNAME:
                    Def = MakeDefaultMsg((ushort)SM_USERNAME, TCreature.ObjIdOf(sd), (ushort)CharColorOf(sd), 0, 0);
                    SendSocket(Def, EDCode.EncodeString(msg.description));
                    break;

                case RM_WINEXP:
                    Def = MakeDefaultMsg((ushort)SM_WINEXP, (int)Abil.Exp, (ushort)msg.lParam1, 0, 0);
                    SendSocket(Def, "");
                    break;

                case RM_LEVELUP:
                    Def = MakeDefaultMsg((ushort)SM_LEVELUP, (int)Abil.Exp, Abil.Level, 0, 0);
                    SendSocket(Def, "");
                    Def = MakeDefaultMsg((ushort)SM_ABILITY, Gold, Job, (ushort)Gold, 0);
                    SendSocket(Def, Lat1(ToRecordBytes(in WAbil)));
                    SendDefMessage(SM_SUBABILITY,
                                   MakeLong(MakeWord((byte)AntiMagic, 0), (ushort)0),
                                   MakeWord((byte)AccuracyPoint, (byte)SpeedPoint),
                                   MakeWord((byte)AntiPoison, (byte)PoisonRecover),
                                   MakeWord((byte)HealthRecover, (byte)SpellRecover), "");
                    break;

                case RM_WEIGHTCHANGED:
                    SendDefMessage(SM_WEIGHTCHANGED, WAbil.Weight, WAbil.WearWeight, WAbil.HandWeight,
                                   ((WAbil.Weight + WAbil.WearWeight + WAbil.HandWeight) ^ 0x3A5F ^ 0x1F35 ^ 0xAA21), "");
                    break;

                case RM_GOLDCHANGED:
                    SendDefMessage(SM_GOLDCHANGED, Gold, 0, 0, 0, "");
                    break;

                case RM_FEATURECHANGED:
                    SendDefMessage(SM_FEATURECHANGED, TCreature.ObjIdOf(sd), LoWord(msg.lParam1), HiWord(msg.lParam1), 0, "");
                    break;

                case RM_CHARSTATUSCHANGED:
                    SendDefMessage(SM_CHARSTATUSCHANGED, TCreature.ObjIdOf(sd), LoWord(msg.lParam1), HiWord(msg.lParam1), msg.wParam, "");
                    break;

                case RM_CLEAROBJECTS:
                    SendDefMessage(SM_CLEAROBJECTS, 0, 0, 0, 0, "");
                    break;

                case RM_MAGIC_LVEXP:
                    SendDefMessage(SM_MAGIC_LVEXP, msg.lParam1, msg.lParam2, LoWord(msg.lParam3), HiWord(msg.lParam3), "");
                    break;

                case RM_DURACHANGE:
                    SendDefMessage(SM_DURACHANGE, msg.lParam1, msg.wParam, LoWord(msg.lParam2), HiWord(msg.lParam2), "");
                    break;

                case RM_CHANGELIGHT:
                    SendDefMessage(SM_CHANGELIGHT, TCreature.ObjIdOf(sd), sd?.Light ?? 0, 0, 0, "");
                    break;

                case RM_LAMPCHANGEDURA:
                    SendDefMessage(SM_LAMPCHANGEDURA, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_DAYCHANGING:
                    {
                        int n;
                        if (PEnvir.Darkness) n = 1;
                        else n = Bright switch { 1 => 0, 3 => 1, _ => 2 };
                        if (PEnvir.DayLight) n = 0;
                        Def = MakeDefaultMsg((ushort)SM_DAYCHANGING, 0, (ushort)Bright, (ushort)n, 0);
                        SendSocket(Def, "");
                    }
                    break;

                // ---------------- 聊天 ----------------
                case RM_HEAR:
                case RM_CRY:
                case RM_WHISPER:
                case RM_SYSMESSAGE:
                case RM_SYSMESSAGE2:
                case RM_SYSMSG_BLUE:
                case RM_GROUPMESSAGE:
                case RM_GUILDMESSAGE:
                case RM_MERCHANTSAY:
                    {
                        int ident; ushort wp;
                        switch (msg.Ident)
                        {
                            case RM_HEAR: ident = SM_HEAR; wp = MakeWord(0, 255); break;
                            case RM_CRY: ident = SM_HEAR; wp = MakeWord(0, 151); break;
                            case RM_WHISPER: ident = SM_WHISPER; wp = MakeWord(252, 255); break;
                            case RM_SYSMESSAGE: ident = SM_SYSMESSAGE; wp = MakeWord(255, 56); break;
                            case RM_SYSMESSAGE2: ident = SM_SYSMESSAGE; wp = MakeWord(219, 255); break;
                            case RM_SYSMSG_BLUE: ident = SM_SYSMESSAGE; wp = MakeWord(255, 252); break;
                            case RM_GROUPMESSAGE: ident = SM_SYSMESSAGE; wp = MakeWord(196, 255); break;
                            case RM_GUILDMESSAGE: ident = SM_GUILDMESSAGE; wp = MakeWord(212, 255); break;
                            default: ident = SM_MERCHANTSAY; wp = 0; break;
                        }
                        Def = MakeDefaultMsg((ushort)ident, TCreature.ObjIdOf(sd), wp, 0, 1);
                        SendSocket(Def, EDCode.EncodeString(msg.description));
                    }
                    break;

                // ---------------- 地面物品 ----------------
                case RM_ITEMSHOW:
                    SendDefMessage(SM_ITEMSHOW, msg.lParam1, msg.lParam2, msg.lParam3, msg.wParam, msg.description);
                    break;

                case RM_ITEMHIDE:
                    SendDefMessage(SM_ITEMHIDE, msg.lParam1, msg.lParam2, msg.lParam3, 0, "");
                    break;

                case RM_DELITEMS:
                    if (msg.lParam1 != 0)
                        SendDelItems(FromIdDel(msg.lParam1));
                    break;

                case RM_GROUPCANCEL:
                    SendDefMessage(SM_GROUPCANCEL, 0, 0, 0, 0, "");
                    break;

                case RM_CHANGEGUILDNAME:
                    SendChangeGuildName();
                    break;

                case RM_MENU_OK:
                    SendDefMessage(SM_MENU_OK, msg.lParam1, 0, 0, 0, msg.description);
                    break;

                case RM_NEXTTIME_PASSWORD:
                    SendDefMessage(SM_NEXTTIME_PASSWORD, 0, 0, 0, 0, "");
                    break;

                case RM_DOSTARTUPQUEST:
                    DoStartupQuestNow();
                    break;

                // ---------------- 登录 / 换图 ----------------
                case RM_LOGON:
                    {
                        int n;
                        if (PEnvir.Darkness) n = 1;
                        else n = Bright switch { 1 => 0, 3 => 1, _ => 2 };
                        if (PEnvir.DayLight) n = 0;

                        Def = MakeDefaultMsg((ushort)SM_NEWMAP, TCreature.ObjIdOf(this), (ushort)CX, (ushort)CY, (ushort)n);
                        SendSocket(Def, EDCode.EncodeString(MapName.Value));

                        SendLogon();

                        GetQueryUserName(this, CX, CY);
                        SendAreaState();
                        SendDefMessage(SM_MAPDESCRIPTION, 0, 0, 0, 0, PEnvir.MapTitle);

                        // 客户端校验值（M2Share 的全局量）
                        Def = MakeDefaultMsg((ushort)SM_CHECK_CLIENTVALID,
                                             Globals.ClientCheckSumValue1,
                                             (ushort)LoWord(Globals.ClientCheckSumValue2),
                                             (ushort)HiWord(Globals.ClientCheckSumValue2), 0);
                        var smsg = new TShortMessage
                        {
                            Ident = (ushort)LoWord(Globals.ClientCheckSumValue3),
                            msg = (ushort)HiWord(Globals.ClientCheckSumValue3),
                        };
                        // 台湾原版：先用 EncodeBuffer 编码成 6Bit 字符串
                        byte[] smsgBytes = ToRecordBytes(in smsg);
                        string encodedSmsg = EDCode.EncodeBuffer(smsgBytes, smsgBytes.Length);
                        SendSocket(Def, encodedSmsg);

                        // 登录后主动发属性/附加属性/装备/魔法
                        SendMsg(this, RM_ABILITY, 0, 0, 0, 0, "");
                        SendMsg(this, RM_SUBABILITY, 0, 0, 0, 0, "");
                        SendMsg(this, RM_SENDUSEITEMS, 0, 0, 0, 0, "");
                        SendMsg(this, RM_SENDMYMAGIC, 0, 0, 0, 0, "");
                    }
                    break;

                case RM_CHANGEMAP:
                    {
                        int n;
                        if (PEnvir.Darkness) n = 1;
                        else n = Bright switch { 1 => 0, 3 => 1, _ => 2 };
                        if (PEnvir.DayLight) n = 0;

                        SendDefMessage(SM_CHANGEMAP, TCreature.ObjIdOf(this), CX, CY, n, msg.description);
                        SendAreaState();
                        SendDefMessage(SM_MAPDESCRIPTION, 0, 0, 0, 0, PEnvir.MapTitle);
                    }
                    break;

                case RM_MERCHANTDLGCLOSE:
                    SendDefMessage(SM_MERCHANTDLGCLOSE, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_SENDGOODSLIST:
                    SendDefMessage(SM_SENDGOODSLIST, msg.lParam1, msg.lParam2, 0, 0, msg.description);
                    break;

                case RM_SENDUSERSELL:
                    SendDefMessage(SM_SENDUSERSELL, msg.lParam1, msg.lParam2, 0, 0, "");
                    break;

                case RM_SENDUSERREPAIR:
                case RM_SENDUSERSPECIALREPAIR:
                    SendDefMessage(SM_SENDUSERREPAIR, msg.lParam1, msg.lParam2, 0, 0, "");
                    break;

                case RM_SENDUSERSTORAGEITEM:
                    SendDefMessage(SM_SENDUSERSTORAGEITEM, msg.lParam1, msg.lParam2, 0, 0, "");
                    break;

                case RM_SENDUSERSTORAGEITEMLIST:
                    ServerSendStorageItemList(msg.lParam1);
                    break;

                case RM_SENDUSERMAKEDRUGITEMLIST:
                    SendDefMessage(SM_SENDUSERMAKEDRUGITEMLIST, msg.lParam1, msg.lParam2, 0, 0, msg.description);
                    break;

                case RM_SENDBUYPRICE:
                    SendDefMessage(SM_SENDBUYPRICE, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_USERSELLITEM_OK:
                    SendDefMessage(SM_USERSELLITEM_OK, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_USERSELLITEM_FAIL:
                    SendDefMessage(SM_USERSELLITEM_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_BUYITEM_SUCCESS:
                    SendDefMessage(SM_BUYITEM_SUCCESS, msg.lParam1, LoWord(msg.lParam2), HiWord(msg.lParam2), 0, "");
                    break;

                case RM_BUYITEM_FAIL:
                    SendDefMessage(SM_BUYITEM_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_MAKEDRUG_SUCCESS:
                    SendDefMessage(SM_MAKEDRUG_SUCCESS, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_MAKEDRUG_FAIL:
                    SendDefMessage(SM_MAKEDRUG_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_SENDDETAILGOODSLIST:
                    SendDefMessage(SM_SENDDETAILGOODSLIST, msg.lParam1, msg.lParam2, msg.lParam3, 0, msg.description);
                    break;

                case RM_SHOWEVENT:
                    {
                        var smsg = new TShortMessage
                        {
                            Ident = (ushort)HiWord(msg.lParam2),
                            msg = 0
                        };
                        var def = MakeDefaultMsg(SM_SHOWEVENT, msg.lParam1, msg.wParam, LoWord(msg.lParam2), (ushort)msg.lParam3);
                        var str = EDCode.EncodeBuffer(ToRecordBytes(in smsg), System.Runtime.CompilerServices.Unsafe.SizeOf<TShortMessage>());
                        SendSocket(def, str);
                    }
                    break;

                case RM_HIDEEVENT:
                    SendDefMessage(SM_HIDEEVENT, msg.lParam1, msg.wParam, msg.lParam2, msg.lParam3, "");
                    break;

                case RM_GROUPPOS:
                    SendDefMessage(SM_GROUPPOS, TCreature.ObjIdOf(this), msg.lParam1, msg.lParam2, msg.lParam3, "");
                    break;

                case RM_BUILDGUILD_OK:
                    SendDefMessage(SM_BUILDGUILD_OK, 0, 0, 0, 0, "");
                    break;

                case RM_BUILDGUILD_FAIL:
                    SendDefMessage(SM_BUILDGUILD_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_DONATE_FAIL:
                    SendDefMessage(SM_DONATE_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_USERREPAIRITEM_OK:
                    SendDefMessage(SM_USERREPAIRITEM_OK, msg.lParam1, msg.lParam2, msg.lParam3, 0, "");
                    break;

                case RM_USERREPAIRITEM_FAIL:
                    SendDefMessage(SM_USERREPAIRITEM_FAIL, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_SENDREPAIRCOST:
                    SendDefMessage(SM_SENDREPAIRCOST, msg.lParam1, 0, 0, 0, "");
                    break;

                case RM_PLAYDICE:
                    {
                        var wl = new TMessageBodyWL
                        {
                            lParam1 = msg.lParam1,
                            lParam2 = msg.lParam2,
                            lTag1 = msg.lParam3,
                            lTag2 = 0
                        };
                        var def = MakeDefaultMsg(SM_PLAYDICE, TCreature.ObjIdOf(this), msg.wParam, 0, 0);
                        var str = EDCode.EncodeBuffer(ToRecordBytes(in wl), System.Runtime.CompilerServices.Unsafe.SizeOf<TMessageBodyWL>())
                                + Compat.Ansi.Latin1.GetBytes(msg.description ?? "");
                        SendSocket(def, str);
                    }
                    break;

                default:
                    // 【事实】原文 Operate 的 else 分支是 `inherited RunMsg(msg)`，
                    // 即转交 TCreature.RunMsg（处理 RM_REFMESSAGE / RM_DELAYMAGIC / RM_MAGSTRUCK 等）。
                    base.RunMsg(msg);
                    break;
            }
        }

        /// <summary>
        /// procedure TUserHuman.SendChangeGuildName（ObjBase.pas 14282）：
        /// 有行会时发 "行会名/职位名"，否则发空串。
        /// </summary>
        public void SendChangeGuildName()
        {
            if (MyGuild != null)
                SendDefMessage(SM_CHANGEGUILDNAME, 0, 0, 0, 0,
                               ((TGuild)MyGuild).GuildName + "/" + GuildRankName);
            else
                SendDefMessage(SM_CHANGEGUILDNAME, 0, 0, 0, 0, "");
        }

        private byte[] CDescBytes(TCreature c)
        {
            var d = CDescOf(c);
            return ToRecordBytes(in d);
        }

        /// <summary>原版 Delphi 所有 TCharDesc 出站都用 EncodeBuffer 6-bit 编码，不能用 Latin1 原始字节。</summary>
        private string EncodeCDesc(TCreature c)
        {
            var d = CDescOf(c);
            byte[] b = ToRecordBytes(in d);
            return EDCode.EncodeBuffer(b, b.Length);
        }

        private TCharDesc CDescOf(TCreature c) => new TCharDesc
        {
            Feature = c?.GetRelFeature(this) ?? 0,
            Status = c?.CharStatus ?? 0,
        };

        /// <summary>把字节数组按 Latin-1 映射成 string（等价于 Delphi 把内存当 AnsiString 用）。</summary>
        private static string Lat1(byte[] b) => Ansi.Latin1.GetString(b);
    }
}
