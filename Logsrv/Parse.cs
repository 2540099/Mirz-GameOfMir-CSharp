// =============================================================================
// 源文件: E:\台湾小火炬\GameOfMir\Source\Logsrv\Parse.pas  (cp950)
// 直译  : TThreadParseList -> Logsrv.ThreadParseList
// 说明  : 定时刷新 ID/IP 投喂列表的后台线程。.NET Thread 为 sealed, 用组合模式
//         持有 System.Threading.Thread, 对外保持与 TThread 一致的 Execute 语义。
// =============================================================================
using System;
using System.IO;
using System.Threading;
using Logsrv.Common;
using Logsrv.Compat;
using static Logsrv.Common.HUtil32;

namespace Logsrv
{
    // TODO: 以下桥接占位, 待 LMain.pas 移植后替换为正式全局对象。
    //   - FeedIDListFile / FeedIPListFile 原本是 mudutil/LMain 中的常量
    //   - FrmMain.MakeApply_ID_List / MakeApply_IP_List 原本是主窗体方法
    internal static class ParseBridge
    {
        public const string FeedIDListFile  = "FeedIDList.txt";   // TODO: 对齐 LMain 中的真实路径
        public const string FeedIPListFile  = "FeedIPList.txt";   // TODO: 对齐 LMain 中的真实路径

        public static void ShowMsg(string msg)
        {
            System.Diagnostics.Debug.WriteLine("[Parse] " + msg);
        }

        public static void MakeApply_ID_List(TQuickList list)
        {
            // TODO: 调用 FrmMain.MakeApply_ID_List(list)
        }

        public static void MakeApply_IP_List(TQuickList list)
        {
            // TODO: 调用 FrmMain.MakeApply_IP_List(list)
        }
    }

    /// <summary>
    /// TThreadParseList 1:1 直译。
    /// Delphi TThread.Create(False) = 非挂起并立即启动, 对应构造末尾 _thread.Start()。
    /// </summary>
    public class ThreadParseList
    {
        public TStringList IDStrList;
        public TStringList IPStrList;
        public TQuickList  IDList;
        public TQuickList  IPList;
        public bool BoFastLoading;

        /// <summary>Delphi TThread.Terminated 的等价标志。</summary>
        public volatile bool Terminated;

        private readonly Thread _thread;

        public ThreadParseList()
        {
            IDStrList = new TStringList();
            IPStrList = new TStringList();
            IDList = new TQuickList();
            IPList = new TQuickList();
            BoFastLoading = false;
            Terminated = false;

            _thread = new Thread(Execute)
            {
                IsBackground = true,
                Name = "ThreadParseList"
            };
            // inherited Create(False) —— 立即启动线程
            _thread.Start();
        }

        // ---- procedure Execute; override ----
        private void Execute()
        {
            int i, n, iday, ihour;
            string str, uid, uip, sday, shour;
            uint rtime = 0;

            while (true)
            {
                if (DelphiSys.GetTickCount() - rtime > 5 * 60 * 1000)
                {
                    rtime = DelphiSys.GetTickCount();

                    // ---- ID 列表 ----
                    try
                    {
                        if (File.Exists(ParseBridge.FeedIDListFile))
                        {
                            IDStrList.Clear();
                            IDStrList.LoadFromFile(ParseBridge.FeedIDListFile);
                            if (IDStrList.Count > 0)
                            {
                                IDList.Clear();
                                char[] div = { ' ', '\t' };
                                for (i = 0; i <= IDStrList.Count - 1; i++)
                                {
                                    str = IDStrList[i].Trim();
                                    str = GetValidStr3(str, out uid, div);
                                    str = GetValidStr3(str, out sday, div);
                                    str = GetValidStr3(str, out shour, div);
                                    iday = Str_ToInt(sday, 0);
                                    ihour = Str_ToInt(shour, 0);
                                    n = DelphiSys.MakeLong(_MAX(iday, 0), _MAX(ihour, 0));
                                    IDList.QAddObject(uid, n);   // TObject(n) -> 装箱
                                    if (!BoFastLoading)
                                        if (i % 100 == 0) Thread.Sleep(1);
                                }
                                ParseBridge.MakeApply_ID_List(IDList);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        ParseBridge.ShowMsg("Exception] loading on IDStrList.");
                    }

                    // ---- IP 列表 ----
                    try
                    {
                        if (File.Exists(ParseBridge.FeedIPListFile))
                        {
                            IPStrList.Clear();
                            IPStrList.LoadFromFile(ParseBridge.FeedIPListFile);
                            if (IPStrList.Count > 0)
                            {
                                IPList.Clear();
                                char[] div = { ' ', '\t' };
                                for (i = 0; i <= IPStrList.Count - 1; i++)
                                {
                                    str = IPStrList[i].Trim();
                                    str = GetValidStr3(str, out uip, div);
                                    str = GetValidStr3(str, out sday, div);
                                    str = GetValidStr3(str, out shour, div);
                                    iday = Str_ToInt(sday, 0);
                                    ihour = Str_ToInt(shour, 0);
                                    n = DelphiSys.MakeLong(_MAX(iday, 0), _MAX(ihour, 0));
                                    IPList.QAddObject(uip, n);
                                    if (!BoFastLoading)
                                        if (i % 50 == 0) Thread.Sleep(1);
                                }
                                ParseBridge.MakeApply_IP_List(IPList);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        ParseBridge.ShowMsg("Exception] loading on IPStrList.");
                    }
                }

                Thread.Sleep(10);
                if (Terminated)
                    return;
            }
        }

        /// <summary>替代 Destroy/Free(): 请求线程退出并释放持有的列表。</summary>
        public void Free()
        {
            Terminated = true;
            try { if (_thread != null && _thread.IsAlive) _thread.Join(2000); } catch { }
            IDStrList = null;
            IPStrList = null;
            IDList = null;
            IPList = null;
        }
    }
}
