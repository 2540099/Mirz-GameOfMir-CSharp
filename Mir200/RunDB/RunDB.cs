using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// RunDB.pas：玩家存档的 DB 通道。
    ///
    /// 【事实】原文通过 `FrmMain.DBSocket`（WinSock 文本流）与 DBServer 通信：
    ///   发送格式 `#&lt;certify&gt;/&lt;data&gt;&lt;编码后的(certify xor $aa, len)&gt;!`，
    ///   接收用 `ArrestStringEx(str,'#','!')` 抽取。
    /// 【实现】socket 见 svMain/DBSocket.cs（TDBSocketClient），这里经两个钩子访问：
    ///   `Globals.DBSocketConnected()` 与 `Globals.DBSendText(string)`。
    /// 【事实】原文 453-525 的 Log SOCKET 段整段包在 `(* … *)` 注释里，
    ///   因此 SendLogDataSocket / ConnectionOpened / ConnectionClosed / SaveLogo /
    ///   SaveSpecFee / SendShareMessage 在非 EI 版本中不参与编译，本移植同样不提供。
    /// 协议编解码（EDCode）与记录布局（MfdbDef）都是真实实现。
    /// </summary>
    public static class RunDB
    {
        // ---- svMain.pas 162/178-183 的全局量 ----
        public static string RDBSocData = "";
        public static bool ReadyDBReceive;
        public static int RunFailCount;
        public static int MirUserLoadCount;
        public static int MirUserSaveCount;
        public static uint CurrentDBloadingTime;
        public static int LatestDBSendMsg;
        public static int LatestDBError;
        public static readonly TCriticalSection csSocLock = new TCriticalSection();

        private static int FCertify;
        private static int FItemNumber;

        // ---- 编解码助手（等价 Move/StrPCopy） ----
        private static string EncodeStruct<T>(in T v) where T : struct
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            System.Runtime.InteropServices.MemoryMarshal.Write(buf, in v);
            return EDCode.EncodeBuffer(buf, size);
        }

        private static void DecodeStruct<T>(string src, ref T v) where T : struct
        {
            int size = System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            byte[] buf = new byte[size];
            EDCode.DecodeBuffer(src, buf, size);
            v = System.Runtime.InteropServices.MemoryMarshal.Read<T>(buf);
        }

        /// <summary>StrPCopy 到定长字节缓冲（Latin-1，尾部补 0）。</summary>
        private static void CopyCStr(Span<byte> buf, string s)
        {
            buf.Clear();
            byte[] b = Compat.Ansi.GetBytes(s);
            int n = Math.Min(b.Length, buf.Length - 1);
            for (int i = 0; i < n; i++) buf[i] = b[i];
        }

        /// <summary>svMain.pas 652：GetCertifyNumber（1..$7FFE 循环）。</summary>
        public static int GetCertifyNumber()
        {
            FCertify++;
            if (FCertify > 0x7FFE) FCertify = 1;
            return FCertify;
        }

        /// <summary>svMain.pas 659：GetItemServerIndex（1..$7FFFFFFE 循环）。</summary>
        public static int GetItemServerIndex()
        {
            FItemNumber++;
            if (FItemNumber > 0x7FFFFFFE) FItemNumber = 1;
            return FItemNumber;
        }

        /// <summary>svMain.pas 1278：DBConnected。</summary>
        public static bool DBConnected => Globals.DBSocketConnected();

        // ------------------------------------------------------------------
        // 记录 <-> 玩家对象
        // ------------------------------------------------------------------

        /// <summary>
        /// FDBLoadHuman（49）：把 FDBRecord 里的数据灌进 TUserHuman。
        /// 【事实】魔法只加载 `GetDefMagicFromID` 能查到的；背包只加载 `Index &gt; 0` 的；
        /// `AllowParty &gt; 0` 即 `AllowGroup := TRUE`。
        /// </summary>
        public static void FDBLoadHuman(in FDBRecord prcd, TUserHuman hum)
        {
            var db = prcd.Block.DBHuman;
            hum.UserName = db.UserName;
            hum.MapName = db.MapName;
            hum.CX = db.CX;
            hum.CY = db.CY;
            hum.Dir = db.Dir;
            hum.Hair = db.Hair;
            hum.Sex = db.Sex;
            hum.Job = db.Job;
            hum.Gold = db.Gold;
            hum.Abil = db.Abil;

            hum.StatusArr = db.StatusArr;
            hum.HomeMap = db.HomeMap;
            hum.HomeX = db.HomeX;
            hum.HomeY = db.HomeY;
            hum.PlayerKillingPoint = db.PKPoint;
            hum.AllowGroup = db.AllowParty > 0;
            hum.FreeGulityCount = db.FreeGulityCount;
            hum.HumAttackMode = db.AttackMode;
            hum.IncHealth = (byte)db.IncHealth;
            hum.IncSpell = (byte)db.IncSpell;
            hum.IncHealing = (byte)db.IncHealing;
            hum.FightZoneDieCount = db.FightZoneDie;
            hum.UserId = db.UserId;
            hum.DBVersion = db.DBVersion;
            hum.BonusApply = db.BonusApply;
            hum.CGHIUseTime = db.CGHIUseTime;
            hum.BodyLuck = SolveDouble(db.BodyLuck);
            hum.BoEnableRecall = db.BoEnableGRecall;
            hum.QuestIndexOpenStates = db.QuestOpenIndex;
            hum.QuestIndexFinStates = db.QuestFinIndex;
            hum.QuestStates = db.Quest;

            var bag = prcd.Block.DBBagItem;
            hum.UseItems[U_DRESS].Value = bag.uDress;
            hum.UseItems[U_WEAPON].Value = bag.uWeapon;
            hum.UseItems[U_RIGHTHAND].Value = bag.uRightHand;
            hum.UseItems[U_NECKLACE].Value = bag.uNecklace;
            hum.UseItems[U_HELMET].Value = bag.uHelmet;
            hum.UseItems[U_ARMRINGL].Value = bag.uArmRingL;
            hum.UseItems[U_ARMRINGR].Value = bag.uArmRingR;
            hum.UseItems[U_RINGL].Value = bag.uRingL;
            hum.UseItems[U_RINGR].Value = bag.uRingR;

            for (int i = 0; i < MAXBAGITEM; i++)
            {
                if (bag.Bags[i].Index > 0)
                    hum.ItemList.Add(new TUserItemRef { Value = bag.Bags[i] });
            }

            var mag = prcd.Block.DBUseMagic;
            for (int i = 0; i < MAXUSERMAGIC; i++)
            {
                if (mag.Magics[i].MagicId > 0)
                {
                    var pdefm = Globals.UserEngine.GetDefMagicFromId(mag.Magics[i].MagicId);
                    if (pdefm.HasValue)
                    {
                        hum.MagicList.Add(new TUserMagic
                        {
                            pDef = new TDefMagicRef { Value = pdefm.Value },
                            MagicId = mag.Magics[i].MagicId,
                            Level = mag.Magics[i].Level,
                            Key = mag.Magics[i].Key,
                            CurTrain = mag.Magics[i].CurTrain,
                        });
                    }
                }
                else
                    break;   // 【原文】遇到空的就停
            }

            var sv = prcd.Block.DBSaveItem;
            for (int i = 0; i < MAXSAVEITEM; i++)
            {
                if (sv.Items[i].Index > 0)
                    hum.SaveItems.Add(new TUserItemRef { Value = sv.Items[i] });
            }
        }

        /// <summary>FDBMakeHumRcd（153）：把 TUserHuman 写回 FDBRecord。</summary>
        public static void FDBMakeHumRcd(TUserHuman hum, ref FDBRecord prcd)
        {
            prcd.Block.DBHuman.UserName = hum.UserName;
            prcd.Block.DBHuman.MapName = hum.MapName;
            prcd.Block.DBHuman.CX = (ushort)hum.CX;
            prcd.Block.DBHuman.CY = (ushort)hum.CY;
            prcd.Block.DBHuman.Dir = hum.Dir;
            prcd.Block.DBHuman.Hair = hum.Hair;
            prcd.Block.DBHuman.Sex = hum.Sex;
            prcd.Block.DBHuman.Job = hum.Job;
            prcd.Block.DBHuman.Gold = hum.Gold;
            prcd.Block.DBHuman.Abil = hum.Abil;

            prcd.Block.DBHuman.StatusArr = hum.StatusArr;
            prcd.Block.DBHuman.HomeMap = hum.HomeMap;
            prcd.Block.DBHuman.HomeX = (ushort)hum.HomeX;
            prcd.Block.DBHuman.HomeY = (ushort)hum.HomeY;
            prcd.Block.DBHuman.PKPoint = hum.PlayerKillingPoint;
            prcd.Block.DBHuman.AllowParty = (byte)(hum.AllowGroup ? 1 : 0);
            prcd.Block.DBHuman.FreeGulityCount = hum.FreeGulityCount;
            prcd.Block.DBHuman.AttackMode = hum.HumAttackMode;
            prcd.Block.DBHuman.IncHealth = (byte)hum.IncHealth;
            prcd.Block.DBHuman.IncSpell = (byte)hum.IncSpell;
            prcd.Block.DBHuman.IncHealing = (byte)hum.IncHealing;
            prcd.Block.DBHuman.FightZoneDie = (byte)hum.FightZoneDieCount;
            prcd.Block.DBHuman.UserId = hum.UserId;
            prcd.Block.DBHuman.DBVersion = (byte)hum.DBVersion;
            prcd.Block.DBHuman.BonusApply = hum.BonusApply;
            prcd.Block.DBHuman.CGHIUseTime = hum.CGHIUseTime;
            prcd.Block.DBHuman.BodyLuck = PackDouble(hum.BodyLuck);
            prcd.Block.DBHuman.BoEnableGRecall = hum.BoEnableRecall;
            prcd.Block.DBHuman.QuestOpenIndex = hum.QuestIndexOpenStates;
            prcd.Block.DBHuman.QuestFinIndex = hum.QuestIndexFinStates;
            prcd.Block.DBHuman.Quest = hum.QuestStates;

            prcd.Block.DBBagItem.uDress = hum.UseItems[U_DRESS].Value;
            prcd.Block.DBBagItem.uWeapon = hum.UseItems[U_WEAPON].Value;
            prcd.Block.DBBagItem.uRightHand = hum.UseItems[U_RIGHTHAND].Value;
            prcd.Block.DBBagItem.uNecklace = hum.UseItems[U_NECKLACE].Value;
            prcd.Block.DBBagItem.uHelmet = hum.UseItems[U_HELMET].Value;
            prcd.Block.DBBagItem.uArmRingL = hum.UseItems[U_ARMRINGL].Value;
            prcd.Block.DBBagItem.uArmRingR = hum.UseItems[U_ARMRINGR].Value;
            prcd.Block.DBBagItem.uRingL = hum.UseItems[U_RINGL].Value;
            prcd.Block.DBBagItem.uRingR = hum.UseItems[U_RINGR].Value;

            for (int i = 0; i < hum.ItemList.Count; i++)
            {
                if (i < MAXBAGITEM)
                    prcd.Block.DBBagItem.Bags[i] = ((TUserItemRef)hum.ItemList[i]).Value;
                else
                    break;
            }

            for (int i = 0; i < MAXUSERMAGIC; i++)
            {
                if (i >= hum.MagicList.Count) break;
                var um = (TUserMagic)hum.MagicList[i];
                prcd.Block.DBUseMagic.Magics[i].MagicId = um.MagicId;
                prcd.Block.DBUseMagic.Magics[i].Level = um.Level;
                prcd.Block.DBUseMagic.Magics[i].Key = um.Key;
                prcd.Block.DBUseMagic.Magics[i].CurTrain = um.CurTrain;
            }

            for (int i = 0; i < hum.SaveItems.Count; i++)
            {
                if (i < MAXSAVEITEM)
                    prcd.Block.DBSaveItem.Items[i] = ((TUserItemRef)hum.SaveItems[i]).Value;
            }
        }

        // ------------------------------------------------------------------
        // 与 DBServer 的文本协议
        // ------------------------------------------------------------------

        /// <summary>MakeDefMsg（37）。</summary>
        private static TDefaultMessage MakeDefMsg(ushort msg, int llong, ushort aparam, ushort atag, ushort nseries)
        {
            return new TDefaultMessage
            {
                Ident = msg,
                Recog = llong,
                Param = aparam,
                Tag = atag,
                Series = nseries,
            };
        }

        /// <summary>
        /// SendRDBSocket（258）：`#'+certify+'/'+data+编码(certify xor $aa, len)+'!'`。
        /// 【事实】只有 `DBConnected` 为真时才发送；发送前清空 `RDBSocData` 并置 `ReadyDBReceive`。
        /// </summary>
        public static void SendRDBSocket(int certify, string data)
        {
            if (!DBConnected) return;

            try { csSocLock.Enter(); RDBSocData = ""; }
            finally { csSocLock.Leave(); }

            int len = data.Length + 6;
            int cert = MakeLong(certify ^ 0xAA, len);
            string cc = EDCode.EncodeBuffer(BitConverter.GetBytes(cert), 4);
            string str = "#" + certify.ToString() + "/" + data + cc + "!";

            ReadyDBReceive = true;
            Globals.DBSendText(str);
        }

        /// <summary>
        /// RunDBWaitMsg（281）：轮询等 DB 回包（最多 waittime 毫秒）。
        /// 【事实】成功解析出 `#cert/数据校验!` 后返回 TRUE；超时打 `[RunDB] DB Wait Error`；
        /// 结束时一律把 `ReadyDBReceive` 置 FALSE。
        /// </summary>
        public static bool RunDBWaitMsg(int cert, out int ident, out int recog, out string rmsg, uint waittime)
        {
            ident = 0;
            recog = 0;
            rmsg = "";
            bool flag = false;
            bool result = false;
            uint start = GetTickCount();

            while (true)
            {
                if (GetTickCount() - start > waittime)
                {
                    LatestDBError = LatestDBSendMsg;
                    break;
                }

                string str = "";
                try
                {
                    csSocLock.Enter();
                    if (RDBSocData.IndexOf('!') >= 0)
                    {
                        str = RDBSocData;
                        RDBSocData = "";
                    }
                }
                finally { csSocLock.Leave(); }

                if (str != "")
                {
                    str = ArrestStringEx(str, "#", "!", out string data);
                    if (data != "")
                    {
                        data = GetValidStr3(data, out string certify, new[] { '/' });
                        int len = data.Length;
                        if (len >= DEFBLOCKSIZE && Str_ToInt(certify, 0) == cert)
                        {
                            ushort w1 = (ushort)(Str_ToInt(certify, 0) ^ 0xAA);
                            ushort w2 = (ushort)len;
                            int v = MakeLong(w1, w2);
                            string cc = EDCode.EncodeBuffer(BitConverter.GetBytes(v), 4);
                            if (CompareBackLStr(data, cc, cc.Length))
                            {
                                string head, body;
                                if (len == DEFBLOCKSIZE)
                                {
                                    head = data;
                                    body = "";
                                }
                                else
                                {
                                    head = DelphiString.Copy(data, 1, DEFBLOCKSIZE);
                                    body = DelphiString.Copy(data, DEFBLOCKSIZE + 1, len - DEFBLOCKSIZE - 6);
                                }
                                var msg = EDCode.DecodeMessage(head);
                                ident = msg.Ident;
                                recog = msg.Recog;
                                rmsg = body;
                                flag = true;
                                result = true;
                            }
                            else
                                RunFailCount++;
                        }
                        else
                            RunFailCount++;
                    }
                    break;
                }
                System.Threading.Thread.Sleep(0);
            }

            if (!flag)
                Globals.MainOutMessage("[RunDB] DB Wait Error " + DateTime.Now.ToString("HH:mm:ss"));

            if (GetTickCount() - start > CurrentDBloadingTime)
                CurrentDBloadingTime = GetTickCount() - start;

            ReadyDBReceive = false;
            return result;
        }

        /// <summary>LoadHumanRcd（353）。</summary>
        public static bool LoadHumanRcd(string uid, string uname, string useraddr, int certify, ref FDBRecord rcd)
        {
            int cer = GetCertifyNumber();
            var def = MakeDefMsg(DB_LOADHUMANRCD, 0, 0, 0, 0);
            var lhuman = new TLoadHuman();
            CopyCStr(lhuman.UsrId, uid);
            CopyCStr(lhuman.ChrName, uname);
            lhuman.CertifyCode = certify;

            string str = EDCode.EncodeMessage(def) + EncodeStruct(lhuman);
            LatestDBSendMsg = DB_LOADHUMANRCD;
            SendRDBSocket(cer, str);

            if (RunDBWaitMsg(cer, out int ident, out int recog, out string body, 5000))
            {
                if (ident == DBR_LOADHUMANRCD)
                {
                    if (recog == 1)
                    {
                        body = GetValidStr3(body, out str, new[] { '/' });
                        string runame = EDCode.DecodeString(str);
                        if (runame == uname)
                        {
                            DecodeStruct(body, ref rcd);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>SaveHumanRcd（393）。</summary>
        public static bool SaveHumanRcd(string uid, string uname, int certify, FDBRecord rcd)
        {
            int cer = GetCertifyNumber();
            LatestDBSendMsg = DB_SAVEHUMANRCD;
            var def = MakeDefMsg(DB_SAVEHUMANRCD, certify, 0, 0, 0);
            SendRDBSocket(cer,
                EDCode.EncodeMessage(def) +
                EDCode.EncodeString(uid) + "/" +
                EDCode.EncodeString(uname) + "/" +
                EncodeStruct(rcd));

            if (RunDBWaitMsg(cer, out int ident, out int recog, out string body, 5000))
            {
                if (ident == DBR_SAVEHUMANRCD && recog == 1)
                    return true;
            }
            return false;
        }

        /// <summary>LoadHumanCharacter（239）：读记录并校验名字/账号。</summary>
        public static bool LoadHumanCharacter(string uid, string usrname, string useraddr, int certify, ref FDBRecord rcd)
        {
            bool result = false;
            rcd = default;
            if (LoadHumanRcd(uid, usrname, useraddr, certify, ref rcd))
            {
                if (rcd.Block.DBHuman.UserName.Value == usrname &&
                    (rcd.Block.DBHuman.UserId.Value == "" ||
                     DelphiString.CompareText(rcd.Block.DBHuman.UserId.Value, uid) == 0))
                    result = true;
            }
            MirUserLoadCount++;
            return result;
        }

        /// <summary>SaveHumanCharacter（252）。</summary>
        public static bool SaveHumanCharacter(string uid, string usrname, int certify, FDBRecord rcd)
        {
            bool result = SaveHumanRcd(uid, usrname, certify, rcd);
            MirUserSaveCount++;
            return result;
        }

        /// <summary>SendCloseUser（421）。</summary>
        public static void SendCloseUser(string uid, int certify)
        {
            if (Globals.ServerClosing) return;
            int cer = GetCertifyNumber();
            string scert = certify.ToString();
            var def = MakeDefMsg(DB_RUNCLOSEUSER, 0, 0, 0, 0);
            LatestDBSendMsg = DB_RUNCLOSEUSER;
            SendRDBSocket(cer, EDCode.EncodeMessage(def) + EDCode.EncodeString(uid + "/" + scert));
            RunDBWaitMsg(cer, out _, out _, out _, 2000);
        }

        /// <summary>SendChangeServer（436）。</summary>
        public static void SendChangeServer(string uid, string chrname, int certify)
        {
            int cer = GetCertifyNumber();
            var def = MakeDefMsg(DB_CHANGESERVER, certify, 0, 0, 0);
            LatestDBSendMsg = DB_CHANGESERVER;
            SendRDBSocket(cer, EDCode.EncodeMessage(def) + EDCode.EncodeString(uid + "/" + chrname));
            RunDBWaitMsg(cer, out _, out _, out _, 2000);
        }
    }
}
