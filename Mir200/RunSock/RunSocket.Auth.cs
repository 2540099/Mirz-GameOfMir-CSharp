using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200
{
    public partial class TRunSocket
    {
        // ------------------------------------------------------------------
        // DoClientCertification（RunSock.pas 596）：网关认证阶段。
        //
        // 客户端数据形态（原文注释）：`**uid/chr/cert/ver/xorcert/checksum/xor2/start`
        // 实际取法：先在整包数据里从 '#' 抓到 '!'，抓到的串再丢掉第 1 个字符，
        // 剩下必须以 `**` 开头（原文 GetCertification 的 str[1]/str[2] 判断）。
        // 认证号必须同时满足 cert = xor1 ^ $F2E44FFF = xor2 ^ $A4A5B277。
        // ------------------------------------------------------------------
        private bool GetCertification(string body, out string uid, out string chrname,
            out int certify, out int clversion, out int clientchecksum, out bool startnew)
        {
            uid = "";
            chrname = "";
            certify = 0;
            clversion = 0;
            clientchecksum = 0;
            startnew = false;
            try
            {
                string str = EDCode.DecodeString(body);
                if (str.Length > 2)
                {
                    if (str[0] == '*' && str[1] == '*')
                    {
                        str = DelphiString.Copy(str, 3, str.Length - 2);
                        str = GetValidStr3(str, out uid, new[] { '/' });
                        str = GetValidStr3(str, out chrname, new[] { '/' });
                        str = GetValidStr3(str, out string scert, new[] { '/' });
                        str = GetValidStr3(str, out string sver, new[] { '/' });
                        str = GetValidStr3(str, out string sxorcert, new[] { '/' });
                        str = GetValidStr3(str, out string checksum, new[] { '/' });
                        str = GetValidStr3(str, out string sxor2, new[] { '/' });

                        string start = str;
                        certify = Str_ToInt(scert, 0);
                        uint checkcert = unchecked((uint)certify);
                        uint xor1 = unchecked((uint)Str_ToInt64(sxorcert, 0));
                        uint xor2 = unchecked((uint)Str_ToInt64(sxor2, 0));

                        startnew = start == "0";
                        if (uid != "" && chrname != "" && checkcert >= 2 &&
                            checkcert == (xor1 ^ 0xF2E44FFF) &&
                            checkcert == (xor2 ^ 0xA4A5B277))
                        {
                            clversion = Str_ToInt(sver, 0);
                            clientchecksum = Str_ToInt(checksum, 0);
                            return true;
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[RunSock] TRunSocket.DoClientCertification.GetCertification exception ");
            }
            return false;
        }

        /// <summary>DoClientCertification（596）。认证成功 → FrontEngine.LoadPlayer；失败 → 踢人。</summary>
        public void DoClientCertification(int gindex, TUserInfo puser, int shandle, string data)
        {
            int bugstep = 0;
            try
            {
                if (puser.UserId == "")
                {
                    if (CharCount(data, '!') >= 1)
                    {
                        // 原文：ArrestStringEx(data, '#', '!', data) 把「抓到的串」写回 data
                        ArrestStringEx(data, "#", "!", out string captured);
                        data = DelphiString.Copy(captured, 2, captured.Length - 1);
                        bugstep = 1;

                        if (GetCertification(data, out string uid, out string chrname,
                                             out int certify, out int clversion,
                                             out int clcheck, out bool startnew))
                        {
                            int availmode = 0;
                            int loginclientversion = 0;
                            int certmode = 0;
                            if (Globals.IdSrv != null)
                                certmode = Globals.IdSrv.GetAdmission(uid, puser.UserAddress, certify,
                                                                      out availmode, out loginclientversion);
                            if (certmode > 0)
                            {
                                puser.Enabled = true;
                                puser.UserId = DelphiString.Trim(uid);
                                puser.UserName = DelphiString.Trim(chrname);
                                puser.Certification = certify;
                                puser.ClientVersion = clversion;
                                try
                                {
                                    Globals.FrontEngine?.LoadPlayer(uid, chrname, puser.UserAddress,
                                        startnew, certify, certmode, availmode, clversion,
                                        loginclientversion, clcheck, shandle,
                                        puser.UserGateIndex, gindex);
                                }
                                catch
                                {
                                    Globals.MainOutMessage?.Invoke("[RunSock] LoadPlay... TRunSocket.DoClientCertification exception");
                                }
                            }
                            else
                            {
                                // 准入失败
                                bugstep = 2;
                                puser.UserId = "* disable *";
                                puser.Enabled = false;
                                CloseUser(gindex, shandle);
                                bugstep = 3;
                                Globals.MainOutMessage?.Invoke("Fail admission:1<" + puser.UserAddress +
                                                              "><" + availmode + ">");
                                if (startnew)
                                    Globals.MainOutMessage?.Invoke("Fail admission:2<" + certmode + "><" +
                                        uid + "><" + chrname + "><" + certify + "><" + clversion +
                                        "><" + clcheck + "><T>");
                                else
                                    Globals.MainOutMessage?.Invoke("Fail admission:2<" + certmode + "><" +
                                        uid + "><" + chrname + "><" + certify + "><" + clversion +
                                        "><" + clcheck + "><F>");
                            }
                        }
                        else
                        {
                            bugstep = 4;
                            puser.UserId = "* disable *";
                            puser.Enabled = false;
                            CloseUser(gindex, shandle);
                            bugstep = 5;
                            Globals.MainOutMessage?.Invoke("invalid admission: \"" + data + "\"");
                        }
                    }
                }
            }
            catch
            {
                Globals.MainOutMessage?.Invoke("[RunSock] TRunSocket.DoClientCertification exception " + bugstep);
            }
        }
    }
}
