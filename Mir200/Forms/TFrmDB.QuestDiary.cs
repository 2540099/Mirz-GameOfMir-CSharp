using System.Collections.Generic;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 1232-1317：TFrmDB.LoadQuestDiary。
    /// 读取 Envir\QuestDiary\001.txt … MAXQUESTINDEXBYTE*8.txt，
    /// 每个文件解析出若干条 TQDDinfo（[标题] 起头，[序号 标题] 另起一条，[@…] 结束收录）。
    /// QuestDiaryList[n-1] 保存第 n 个文件的结果；文件不存在时填 null。
    /// </summary>
    public partial class TFrmDB
    {
        /// <summary>LocalDB.pas 1233 的嵌套函数 XXStr：3 位补零。</summary>
        private static string XXStr(int n)
        {
            if (n >= 1000) return DelphiString.IntToStr(n);
            if (n >= 100) return "0" + DelphiString.IntToStr(n);
            return "00" + DelphiString.IntToStr(n);
        }

        public const string STARTUPDIR = "Startup\\";
        public const string STARTUPQUESTFILE = "StartupQuest";

        /// <summary>
        /// LoadStartupQuest（LocalDB.pas 1202）：存在 Envir\Startup\StartupQuest.txt 时，
        /// 建一个不可见的任务 NPC（MapName='0'，NAME=StartupQuest）。
        /// </summary>
        public static int LoadStartupQuest()
        {
            int Result = 1;
            string dir = Globals.EnvirDir + STARTUPDIR;

            if (!Directory.Exists(Compat.Ansi.RealPath(dir)))
            {
                try { Directory.CreateDirectory(Compat.Ansi.RealPath(dir)); } catch { }
            }

            if (File.Exists(Compat.Ansi.RealPath(dir + STARTUPQUESTFILE + ".txt")))
            {
                var npc = new TMerchant();
                npc.MapName.Value = "0";
                npc.CX = 0;
                npc.CY = 0;
                npc.UserName.Value = STARTUPQUESTFILE;
                npc.NpcFace = 0;
                npc.Appearance = 0;
                npc.DefineDirectory = STARTUPDIR;
                npc.BoInvisible = true;
                npc.BoUseMapFileName = false;

                Globals.UserEngine.NpcList.Add(npc);
                Globals.StartupQuestNpc = npc;
            }
            else
                Result = -1;

            return Result;
        }

        /// <summary>
        /// 【事实】Result 初值 1，正文从不改动，因此恒返回 1；
        /// 调用方（ObjBase.pas 11547 / svMain.pas 944）用 `&lt; 0` 判定失败，永远不成立。
        /// </summary>
        public static int LoadQuestDiary()
        {
            int Result = 1;

            // 先释放旧的 QuestDiaryList 内容（Delphi 手工 Free/Dispose，这里交给 GC）
            Globals.QuestDiaryList.Clear();

            bool bobegin = false;

            for (int n = 1; n <= MAXQUESTINDEXBYTE * 8; n++)
            {
                List<TQDDinfo> diarylist = null;

                string flname = Globals.EnvirDir + QUESTDIARYDIR + XXStr(n) + ".txt";
                if (File.Exists(Compat.Ansi.RealPath(flname)))
                {
                    string title = "";
                    TQDDinfo pqdd = default;

                    var strlist = new TStringList();
                    strlist.LoadFromFile(flname);
                    for (int i = 0; i < strlist.Count; i++)
                    {
                        string str = strlist[i];
                        if (str == "") continue;
                        if (str[0] == ';') continue;

                        if (str[0] == '[' && str.Length > 2)
                        {
                            if (title == "")
                            {
                                ArrestStringEx(str, "[", "]", out title);
                                diarylist = new List<TQDDinfo>();
                                pqdd = new TQDDinfo
                                {
                                    Index = n,
                                    Title = title,
                                    SList = new TStringList()
                                };
                                diarylist.Add(pqdd);
                                bobegin = true;
                                continue;
                            }

                            if (str[1] != '@')
                            {
                                str = GetValidStr3(str, out string numstr, new[] { ' ', '\t' });
                                ArrestStringEx(numstr, "[", "]", out numstr);
                                pqdd = new TQDDinfo
                                {
                                    Index = DelphiString.Str_ToInt(numstr, 0),
                                    Title = str,
                                    SList = new TStringList()
                                };
                                diarylist.Add(pqdd);
                                bobegin = true;
                            }
                            else
                            {
                                bobegin = false;
                            }
                        }
                        else
                        {
                            if (bobegin)
                                pqdd.SList.Add(str);
                        }
                    }
                }

                // 【原文】diarylist = nil 时也 Add(nil)，保持序号与下标一一对应
                Globals.QuestDiaryList.Add(diarylist);
            }

            return Result;
        }
    }
}
