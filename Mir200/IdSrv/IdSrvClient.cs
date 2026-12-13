using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    /// <summary>
    /// IdSrvClient.pas TAdmission（PTAdmission 指针语义，用 class）。
    /// 字段与 Grobal2.TAdmission 一致，Selected 在原文里只写不读。
    /// </summary>
    public class TAdmissionInfo
    {
        public string usrid = "";
        public string ipaddr = "";
        public int Certification;
        public int PayMode;
        public bool Selected;
        public int AvailableMode;
        public int ClientVersion;
    }

    /// <summary>
    /// IdSrvClient.pas 16-428：TFrmIDSoc —— 与登录服（IDS）的长连接。
    ///
    /// 协议：`(ident/body...)`，ident 为 ISM_ 常量；
    /// 本端发送 `(ISM_USERCLOSED/uid/cert)` 等，接收登录服下发的准入/踢人/在线数。
    /// socket 用 object/布尔抽象，发送由 Globals.IdSrvSendText 完成。
    /// </summary>
    public class TFrmIDSoc
    {
        private TList AdmissionList = new TList();      // of TAdmissionInfo
        private TStringList ShareIPList = new TStringList();
        private uint LoginServerCheckTime;

        public string ServerAddress = "";
        public int ServerPort;
        public string IdSocStr = "";
        public object Socket;
        public bool Connected;

        /// <summary>FormCreate（62）：从 !setup.txt 读 IDSAddr/IDSPort。</summary>
        public void FormCreate(string setupFile = ".\\!setup.txt")
        {
            Socket = null;
            if (File.Exists(Compat.Ansi.RealPath(setupFile)))
            {
                var ini = new TIniFile(setupFile);
                ServerAddress = ini.ReadString("Server", "IDSAddr", "210.121.143.204");
                ServerPort = ini.ReadInteger("Server", "IDSPort", 5600);
            }
            else
                TServerMain.MainOutMessage(setupFile + " not found");

            AdmissionList = new TList();
            ShareIPList = new TStringList();
            LoadShareIPList();
            LoginServerCheckTime = GetTickCount();
        }

        /// <summary>LoadShareIPList（96）：原函数体整段被注释，等价空实现。</summary>
        public void LoadShareIPList()
        {
            // 【原文】函数体全部注释掉，ShareIPList 永远为空
        }

        /// <summary>Timer1Timer（103）：地址非空且未连接时尝试连接。</summary>
        public void Timer1Timer()
        {
            if (ServerAddress != "" && !Connected)
                Globals.IdSrvConnect?.Invoke();
        }

        public void IDSocketConnect(object socket)
        {
            Socket = socket;
            Connected = true;
            // 连上登录服后先发送服务器名注册，登录服按 !AddrTable.txt 匹配后才保持连接
            SendText(Globals.ServerName);
            // 再发送在线人数
            SendUserCount(Globals.GetRealUserCount());
        }

        public void IDSocketDisconnect()
        {
            Connected = false;
            Socket = null;
        }

        public void IDSocketRead(string text)
        {
            lock (Globals.csShare)
            {
                IdSocStr += text;
            }
        }

        /// <summary>Initialize（141）。</summary>
        public void Initialize()
        {
            Globals.IdSrvAddress = ServerAddress;
            Globals.IdSrvPort = ServerPort;
            Globals.IdSrvConnect?.Invoke();
        }

        private void SendText(string str)
        {
            if (!Connected) return;
            Globals.IdSrvSendText?.Invoke(Socket, "(" + str + ")");
        }

        /// <summary>SendUserClose（149）。</summary>
        public void SendUserClose(string uid, int cert)
        {
            SendText(DelphiString.IntToStr(ISM_USERCLOSED) + "/" + uid + "/" + DelphiString.IntToStr(cert));
        }

        /// <summary>SendGameTimeOfTimeCardUser（154）：【原文】整个函数体被注释，实际不发包。</summary>
        public void SendGameTimeOfTimeCardUser(string uid, int gametime_min)
        {
            // 【原文】注释掉
        }

        /// <summary>SendUserShiftToVentureServer（165）。</summary>
        public void SendUserShiftToVentureServer(string svname, string uid, int cert)
        {
            SendText(DelphiString.IntToStr(ISM_SHIFTVENTURESERVER) + "/" + svname + "/" + uid + "/" +
                     DelphiString.IntToStr(cert));
        }

        /// <summary>SendUserCount（173）。</summary>
        public void SendUserCount(int ucount)
        {
            SendText(DelphiString.IntToStr(ISM_USERCOUNT) + "/" + Globals.ServerName + "/" +
                     DelphiString.IntToStr(Globals.ServerIndex) + "/" + DelphiString.IntToStr(ucount));
        }

        /// <summary>DecodeSocStr（179）。</summary>
        public void DecodeSocStr()
        {
            string BufStr;
            lock (Globals.csShare)
            {
                if (DelphiString.Pos(")", IdSocStr) <= 0) return;
                BufStr = IdSocStr;
                IdSocStr = "";
            }

            try
            {
                while (DelphiString.Pos(")", BufStr) > 0)
                {
                    BufStr = ArrestStringEx(BufStr, "(", ")", out string str);
                    if (str != "")
                    {
                        string body = GetValidStr3(str, out string head, new[] { '/' });
                        int ident = Str_ToInt(head, 0);
                        switch (ident)
                        {
                            case ISM_PASSWDSUCCESS: GetPasswdSuccess(body); break;
                            case ISM_CANCELADMISSION: GetCancelAdmission(body); break;
                            case ISM_SHIFTVENTURESERVER:
                                if (Globals.BoVentureServer)
                                {
                                    // 【原文】空分支
                                }
                                break;
                            case ISM_TOTALUSERCOUNT: GetTotalUserCount(body); break;
                            case ISM_ACCOUNTEXPIRED: GetAccountExpired(body); break;
                            // ISM_USAGEINFORMATION 在原文里被注释掉
                        }
                    }
                    else
                        break;
                }
                lock (Globals.csShare)
                {
                    IdSocStr = BufStr + IdSocStr;
                }
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.DecodeSocStr");
            }
        }

        /// <summary>GetPasswdSuccess（248）。</summary>
        private void GetPasswdSuccess(string body)
        {
            try
            {
                body = GetValidStr3(body, out string uid, new[] { '/' });
                body = GetValidStr3(body, out string certstr, new[] { '/' });
                body = GetValidStr3(body, out string paystr, new[] { '/' });
                body = GetValidStr3(body, out string availablestr, new[] { '/' });
                body = GetValidStr3(body, out string ipaddr, new[] { '/' });
                body = GetValidStr3(body, out string cversion, new[] { '/' });
                int avail = Str_ToInt(availablestr, 0);
                AddAdmission(uid, ipaddr, Str_ToInt(certstr, 0), Str_ToInt(paystr, 0), avail, Str_ToInt(cversion, 0));
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.GetPasswdSuccess");
            }
        }

        /// <summary>GetCancelAdmission（270）。</summary>
        private void GetCancelAdmission(string body)
        {
            try
            {
                string certstr = GetValidStr3(body, out string uid, new[] { '/' });
                int cert = Str_ToInt(certstr, 0);
                DelAdmission(cert);
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.GetCancelAdmission");
            }
        }

        /// <summary>AddAdmission（291）。</summary>
        private void AddAdmission(string uid, string ipaddr, int certify, int paymode, int available, int clversion)
        {
            var pa = new TAdmissionInfo
            {
                usrid = uid,
                ipaddr = ipaddr,
                Certification = certify,
                PayMode = paymode,
                Selected = false,
                AvailableMode = available,
                ClientVersion = clversion
            };
            lock (Globals.csShare) AdmissionList.Add(pa);
        }

        /// <summary>DelAdmission（311）：按认证号踢人。</summary>
        private void DelAdmission(int certify)
        {
            string kickid = "";
            lock (Globals.csShare)
            {
                for (int i = 0; i < AdmissionList.Count; i++)
                {
                    var pa = (TAdmissionInfo)AdmissionList[i];
                    if (pa.Certification == certify)
                    {
                        kickid = pa.usrid;
                        AdmissionList.Delete(i);
                        break;
                    }
                }
            }
            if (kickid != "")
                Globals.RunSocketInstance?.CloseUserId(kickid, certify);
        }

        /// <summary>
        /// GetAdmission（340）：按认证号取准入信息。
        /// 0 = 不存在 / 1 = 免费(PayMode 0) / 2 = 计时(PayMode 1) / 3 = 包月(PayMode 2)。
        /// 【原文】按 uid/ipaddr 的校验整段被注释，只比认证号。
        /// </summary>
        public int GetAdmission(string uid, string ipaddr, int cert, out int availmode, out int clversion)
        {
            int Result = 0;
            availmode = 0;
            clversion = 0;
            try
            {
                lock (Globals.csShare)
                {
                    for (int i = 0; i < AdmissionList.Count; i++)
                    {
                        var pa = (TAdmissionInfo)AdmissionList[i];
                        if (pa.Certification == cert)
                        {
                            switch (pa.PayMode)
                            {
                                case 2: Result = 3; break;
                                case 1: Result = 2; break;
                                case 0: Result = 1; break;
                            }
                            availmode = pa.AvailableMode;
                            clversion = pa.ClientVersion;
                            break;
                        }
                    }
                }
            }
            catch
            {
                TServerMain.MainOutMessage("[RunSock->FrmIdSoc] GetAdmission exception");
            }
            return Result;
        }

        /// <summary>GetTotalUserCount（390）。</summary>
        private void GetTotalUserCount(string body)
        {
            Globals.TotalUserCount = Str_ToInt(body, 0);
        }

        /// <summary>GetAccountExpired（395）。</summary>
        private void GetAccountExpired(string body)
        {
            try
            {
                string certstr = GetValidStr3(body, out string uid, new[] { '/' });
                int cert = Str_ToInt(certstr, 0);
                if (!Globals.BoTestServer && !Globals.BoServiceMode)
                {
                    Globals.UserEngine.AccountExpired(uid);
                    DelAdmission(cert);
                }
            }
            catch
            {
                TServerMain.MainOutMessage("[Exception] FrmIdSoc.GetCancelAdmission");
            }
        }

        /// <summary>GetUsageInformation（412）：原文在 DecodeSocStr 里被注释，保留实现以便恢复。</summary>
        public void GetUsageInformation(string body)
        {
            body = GetValidStr3(body, out string scurmon, new[] { '/' });
            body = GetValidStr3(body, out string stotalmon, new[] { '/' });
            body = GetValidStr3(body, out string slastmon, new[] { '/' });
            body = GetValidStr3(body, out string sgross, new[] { '/' });
            body = GetValidStr3(body, out string sgrosscount, new[] { '/' });

            Globals.CurrentMonthlyCard = Str_ToInt(scurmon, 0);
            Globals.TotalTimeCardUsage = Str_ToInt(stotalmon, 0);
            Globals.LastMonthTotalTimeCardUsage = Str_ToInt(slastmon, 0);
            Globals.GrossTimeCardUsage = Str_ToInt(sgross, 0);
            Globals.GrossResetCount = Str_ToInt(sgrosscount, 0);
        }
    }
}
