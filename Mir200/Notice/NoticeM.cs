using System.IO;
using Mir200.Common;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>NoticeM.pas 14：TNoticeList。</summary>
    public class TNoticeList
    {
        public string Name = "";
        public TStringList List;          // 未加载时为 null
        public bool Valid = true;
    }

    /// <summary>
    /// NoticeM.pas：按名字缓存 `.\Notice\名字.txt` 的内容（最多 100 条）。
    /// 第一次访问时懒加载；RefreshNoticeList 只重读「已经有名字」的槽位。
    /// </summary>
    public class TNoticeManager
    {
        public const int MAXNOTICE = 100;

        /// <summary>【事实】原文是变量而不是常量：NoticeDir = '.\Notice\'。</summary>
        public static string NoticeDir = ".\\Notice\\";

        public TNoticeList[] Notices = new TNoticeList[MAXNOTICE];

        public TNoticeManager()
        {
            for (int i = 0; i < MAXNOTICE; i++)
                Notices[i] = new TNoticeList();
        }

        /// <summary>RefreshNoticeList（49）。</summary>
        public void RefreshNoticeList()
        {
            for (int i = 0; i < MAXNOTICE; i++)
            {
                string flname = NoticeDir + Notices[i].Name + ".txt";
                if (File.Exists(Compat.Ansi.RealPath(flname)))
                {
                    try
                    {
                        if (Notices[i].List == null) Notices[i].List = new TStringList();
                        Notices[i].List.LoadFromFile(flname);
                    }
                    catch
                    {
                        TServerMain.MainOutMessage("Error in loading notice text. file name is " + flname);
                    }
                }
            }
        }

        /// <summary>GetNoticList（68）：取某公告；不存在时占用第一个空槽并读文件。</summary>
        public bool GetNoticList(string nname, TStringList slist)
        {
            bool Result = false;
            bool noentry = true;
            int i;

            for (i = 0; i < MAXNOTICE; i++)
            {
                if (DelphiString.CompareText(Notices[i].Name, nname) == 0)
                {
                    if (Notices[i].List != null)
                    {
                        slist.Assign(Notices[i].List);
                        Result = true;
                    }
                    noentry = false;
                    break;
                }
            }

            if (noentry)
            {
                for (i = 0; i < MAXNOTICE; i++)
                {
                    if (Notices[i].Name == "")
                    {
                        string flname = NoticeDir + nname + ".txt";
                        if (File.Exists(Compat.Ansi.RealPath(flname)))
                        {
                            try
                            {
                                if (Notices[i].List == null) Notices[i].List = new TStringList();
                                Notices[i].List.LoadFromFile(flname);
                                slist.Assign(Notices[i].List);
                            }
                            catch
                            {
                                TServerMain.MainOutMessage("Error in loading notice text. file name is " + flname);
                            }
                            Notices[i].Name = nname;
                            Result = true;
                        }
                        break;
                    }
                }
            }
            return Result;
        }
    }
}
