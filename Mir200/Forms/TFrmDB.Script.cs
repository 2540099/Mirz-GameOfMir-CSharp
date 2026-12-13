using System;
using System.IO;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;
using static Mir200.Compat.DelphiSys;

namespace Mir200.Forms
{
    /// <summary>
    /// LocalDB.pas 1327-1994：NPC / 市场脚本解析（LoadMarketDef / LoadNpcDef）。
    /// </summary>
    public partial class TFrmDB
    {
        /// <summary>
        /// svMain.pas 16：TAIWANVERSION = true。为真时不做 `\` → #$A 的替换。
        /// 【实现】原文是编译期常量；这里用 static readonly 以免产生 CS0162 不可达代码警告。
        /// </summary>
        public static readonly bool TAIWANVERSION = true;

        public const string QUESTDIARYDIR = "QuestDiary\\";
        public const string QUESTDEFINEDIR = "Defines\\";

        /// <summary>#DEFINE 的条目。</summary>
        private class TDefineInfo
        {
            public string defname = "";
            public string defvalue = "";
        }

        /// <summary>
        /// CutAndAddFromFile（1327）：从脚本文件里截取 `[tagstr]` 段追加到 list。
        /// 【事实】遇到 `{` 行跳过、遇到 `}` 行结束并返回 TRUE。
        /// </summary>
        public static bool CutAndAddFromFile(string flname, string tagstr, TStringList list)
        {
            bool Result = false;
            if (File.Exists(Compat.Ansi.RealPath(flname)))
            {
                var strlist = new TStringList();
                strlist.LoadFromFile(flname);
                tagstr = "[" + tagstr + "]";
                bool bobegin = false;
                for (int i = 0; i < strlist.Count; i++)
                {
                    string str = DelphiString.Trim(strlist[i]);
                    if (str != "")
                    {
                        if (!bobegin)
                        {
                            if (str[0] == '[')
                            {
                                if (DelphiString.CompareText(str, tagstr) == 0)
                                {
                                    bobegin = true;
                                    list.Add(str);
                                }
                            }
                        }
                        else
                        {
                            if (str[0] == '{') continue;
                            if (str[0] == '}')
                            {
                                bobegin = false;
                                Result = true;
                                break;
                            }
                            list.Add(str);
                        }
                    }
                }
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // 条件 / 动作 解码
        // ------------------------------------------------------------------
        private static bool DecodeConditionStr(string srcstr, TQuestConditionInfo pqc)
        {
            bool Result = false;
            srcstr = GetValidStrCap(srcstr, out string cmdstr, new[] { ' ', '\t' });
            srcstr = GetValidStrCap(srcstr, out string paramstr, new[] { ' ', '\t' });
            srcstr = GetValidStrCap(srcstr, out string tagstr, new[] { ' ', '\t' });
            cmdstr = DelphiString.UpperCase(cmdstr);
            int ident = 0;

            if (cmdstr == "CHECK")
            {
                ident = QI_CHECK;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "CHECKOPEN")
            {
                ident = QI_CHECKOPENUNIT;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "CHECKUNIT")
            {
                ident = QI_CHECKUNIT;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "RANDOM") ident = QI_RANDOM;
            if (cmdstr == "GENDER") ident = QI_GENDER;
            if (cmdstr == "DAYTIME") ident = QI_DAYTIME;
            if (cmdstr == "CHECKLEVEL") ident = QI_CHECKLEVEL;
            if (cmdstr == "CHECKJOB") ident = QI_CHECKJOB;

            if (cmdstr == "CHECKITEM") ident = QI_CHECKITEM;
            if (cmdstr == "CHECKITEMW") ident = QI_CHECKITEMW;
            if (cmdstr == "CHECKGOLD") ident = QI_CHECKGOLD;
            if (cmdstr == "ISTAKEITEM") ident = QI_ISTAKEITEM;
            if (cmdstr == "CHECKDURA") ident = QI_CHECKDURA;
            if (cmdstr == "CHECKDURAEVA") ident = QI_CHECKDURAEVA;

            if (cmdstr == "DAYOFWEEK") ident = QI_DAYOFWEEK;
            if (cmdstr == "HOUR") ident = QI_TIMEHOUR;
            if (cmdstr == "MIN") ident = QI_TIMEMIN;

            if (cmdstr == "CHECKPKPOINT") ident = QI_CHECKPKPOINT;
            if (cmdstr == "CHECKLUCKYPOINT") ident = QI_CHECKLUCKYPOINT;
            if (cmdstr == "CHECKMONMAP") ident = QI_CHECKMON_MAP;
            if (cmdstr == "CHECKMONAREA") ident = QI_CHECKMON_AREA;
            if (cmdstr == "CHECKHUM") ident = QI_CHECKHUM;
            if (cmdstr == "CHECKBAGGAGE") ident = QI_CHECKBAGGAGE;
            //6-11
            if (cmdstr == "CHECKNAMELIST") ident = QI_CHECKNAMELIST;
            if (cmdstr == "CHECK_DELETE_NAMELIST") ident = QI_CHECKANDDELETENAMELIST;
            if (cmdstr == "CHECK_DELETE_IDLIST") ident = QI_CHECKANDDELETEIDLIST;
            //*dq
            if (cmdstr == "IFGETDAILYQUEST") ident = QI_IFGETDAILYQUEST;
            if (cmdstr == "RANDOMEX") ident = QI_RANDOMEX;
            if (cmdstr == "CHECKDAILYQUEST") ident = QI_CHECKDAILYQUEST;

            if (cmdstr == "EQUAL") ident = QI_EQUAL;
            if (cmdstr == "LARGE") ident = QI_LARGE;
            if (cmdstr == "SMALL") ident = QI_SMALL;

            if (ident > 0)
            {
                pqc.IfIdent = ident;
                if (paramstr != "" && paramstr[0] == '"')
                {
                    ArrestStringEx(paramstr, "\"", "\"", out string p2);
                    paramstr = p2;
                }
                pqc.IfParam = paramstr;
                if (tagstr != "" && tagstr[0] == '"')
                {
                    ArrestStringEx(tagstr, "\"", "\"", out string t2);
                    tagstr = t2;
                }
                pqc.IfTag = tagstr;
                if (IsStringNumber(paramstr))
                    pqc.IfParamVal = Str_ToInt(paramstr, 0);
                if (IsStringNumber(tagstr))
                    pqc.IfTagVal = Str_ToInt(tagstr, 0);
                Result = true;
            }
            return Result;
        }

        private static bool DecodeActionStr(string srcstr, TQuestActionInfo pqa)
        {
            bool Result = false;
            srcstr = GetValidStrCap(srcstr, out string cmdstr, new[] { ' ', '\t' });
            srcstr = GetValidStrCap(srcstr, out string paramstr, new[] { ' ', '\t' });
            srcstr = GetValidStrCap(srcstr, out string tagstr, new[] { ' ', '\t' });
            srcstr = GetValidStrCap(srcstr, out string extrastr, new[] { ' ', '\t' });
            cmdstr = DelphiString.UpperCase(cmdstr);
            int ident = 0;

            if (cmdstr == "SET")
            {
                ident = QA_SET;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "RESET")
            {
                ident = QA_RESET;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
            }
            if (cmdstr == "SETOPEN")
            {
                ident = QA_OPENUNIT;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "SETUNIT")
            {
                ident = QA_SETUNIT;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
                if (!IsStringNumber(paramstr)) ident = 0;
                if (!IsStringNumber(tagstr)) ident = 0;
            }
            if (cmdstr == "RESETUNIT")
            {
                ident = QA_RESETUNIT;
                paramstr = ArrestStringEx(paramstr, "[", "]", out string a1); paramstr = a1;
            }
            if (cmdstr == "TAKE") ident = QA_TAKE;
            if (cmdstr == "GIVE") ident = QA_GIVE;
            if (cmdstr == "TAKEW") ident = QA_TAKEW;
            if (cmdstr == "CLOSE") ident = QA_CLOSE;
            if (cmdstr == "MAPMOVE") ident = QA_MAPMOVE;
            if (cmdstr == "MAP") ident = QA_MAPRANDOM;
            if (cmdstr == "BREAK") ident = QA_BREAK;
            if (cmdstr == "TIMERECALL") ident = QA_TIMERECALL;
            if (cmdstr == "BREAKTIMERECALL") ident = QA_BREAKTIMERECALL;
            if (cmdstr == "PARAM1") ident = QA_PARAM1;
            if (cmdstr == "PARAM2") ident = QA_PARAM2;
            if (cmdstr == "PARAM3") ident = QA_PARAM3;
            if (cmdstr == "PARAM4") ident = QA_PARAM4;
            if (cmdstr == "TAKECHECKITEM") ident = QA_TAKECHECKITEM;
            if (cmdstr == "MONGEN") ident = QA_MONGEN;
            if (cmdstr == "MONCLEAR") ident = QA_MONCLEAR;
            if (cmdstr == "MOV") ident = QA_MOV;
            if (cmdstr == "INC") ident = QA_INC;
            if (cmdstr == "DEC") ident = QA_DEC;
            if (cmdstr == "SUM") ident = QA_SUM;
            if (cmdstr == "MOVR") ident = QA_MOVRANDOM;

            if (cmdstr == "EXCHANGEMAP") ident = QA_EXCHANGEMAP;
            if (cmdstr == "RECALLMAP") ident = QA_RECALLMAP;
            if (cmdstr == "ADDBATCH") ident = QA_ADDBATCH;
            if (cmdstr == "BATCHDELAY") ident = QA_BATCHDELAY;
            if (cmdstr == "BATCHMOVE") ident = QA_BATCHMOVE;
            if (cmdstr == "PLAYDICE") ident = QA_PLAYDICE;
            //6-11
            if (cmdstr == "ADDNAMELIST") ident = QA_ADDNAMELIST;
            if (cmdstr == "DELNAMELIST") ident = QA_DELETENAMELIST;
            //*DQ
            if (cmdstr == "RANDOMSETDAILYQUEST") ident = QA_RANDOMSETDAILYQUEST;
            if (cmdstr == "SETDAILYQUEST") ident = QA_SETDAILYQUEST;

            if (cmdstr == "GOQUEST") ident = QA_GOTOQUEST;
            if (cmdstr == "ENDQUEST") ident = QA_ENDQUEST;
            if (cmdstr == "GOTO") ident = QA_GOTO;

            if (ident > 0)
            {
                pqa.ActIdent = ident;
                if (paramstr != "" && paramstr[0] == '"')
                {
                    ArrestStringEx(paramstr, "\"", "\"", out string p2);
                    paramstr = p2;
                }
                pqa.ActParam = paramstr;
                if (tagstr != "" && tagstr[0] == '"')
                {
                    tagstr = ArrestStringEx(tagstr, "\"", "\"", out string t2);
                    tagstr = t2;
                }
                pqa.ActTag = tagstr;
                pqa.ActExtra = extrastr;
                if (IsStringNumber(paramstr))
                    pqa.ActParamVal = Str_ToInt(paramstr, 0);
                if (IsStringNumber(tagstr))
                    pqa.ActTagVal = Str_ToInt(tagstr, 1);
                if (IsStringNumber(extrastr))
                    pqa.ActExtraVal = Str_ToInt(extrastr, 1);
                Result = true;
            }
            return Result;
        }

        // ------------------------------------------------------------------
        // 主解析
        // ------------------------------------------------------------------
        /// <summary>
        /// LoadMarketDef（1370）：解析 `EnvirDir + basedir + marketname + .txt`。
        /// 【事实】流程：多轮 #CALL 展开 → #DEFINE/#INCLUDE/#SETHOME 收集 → 定义替换 →
        /// 逐行状态机解析 `{Quest}` / `#IF` / `[Title]` / `#IF/#ACT/#SAY/#ELSEACT/#ELSESAY` / `[Goods]`。
        /// `bomarket = false` 时（NPC 而非商人）不处理 `%价格率`、`+收购类别`、`[Goods]`。
        /// </summary>
        public static int LoadMarketDef(TNormNpc npc, string basedir, string marketname, bool bomarket)
        {
            int step = 0;
            int questnumber = 0;
            int reqidx = 0;
            string taghomestr = "";

            string flname = Globals.EnvirDir + basedir + marketname + ".txt";
            // flname 中的中文部分是 Latin1-mojibake（GBK 字节按 Latin1 解码），
            // 而 File.Exists/Open 用真正的 Unicode 路径，必须先转回 GBK→Unicode，
            // 否则中文文件名（如 恶魔树-4.txt）在磁盘上存在却判为不存在。
            string flnameReal = Compat.Ansi.BytesToUi(flname);

            if (!File.Exists(Compat.Ansi.RealPath(flnameReal)))
            {
                Globals.MainOutMessage("File open failure : " + flname);
                return 1;
            }

            var strlist = new TStringList();
            try
            {
                strlist.LoadFromFile(flnameReal);
            }
            catch
            {
                return -1;
            }

            // ---- 局部函数 ----
            void AddAvailableCommands(string npcsaying, TStringList cmdlist)
            {
                string str = npcsaying;
                while (true)
                {
                    if (str == "") break;
                    str = ArrestStringEx(str, "@", ">", out string capture);
                    if (capture != "")
                        cmdlist.Add("@" + capture);
                    else
                        break;
                }
            }

            TQuestRecord NewQuest()
            {
                var pq = new TQuestRecord();
                pq.BoRequire = false;
                reqidx = 0;
                npc.Sayings.Add(pq);
                return pq;
            }

            int ApplyCallProcedure(TStringList srclist)
            {
                int calls = 0;
                int bound = srclist.Count;      // Delphi 的 for 上界只求值一次
                for (int i = 0; i < bound; i++)
                {
                    string str = DelphiString.Trim(srclist[i]);
                    if (str != "")
                    {
                        if (str[0] == '#')
                        {
                            if (CompareLStr(str, "#CALL", 5))
                            {
                                str = ArrestStringEx(str, "[", "]", out string data);
                                string flname2 = DelphiString.Trim(data);
                                string str2 = DelphiString.Trim(str);
                                if (CutAndAddFromFile(Globals.EnvirDir + QUESTDIARYDIR + flname2, str2, srclist))
                                {
                                    srclist[i] = "#ACT";
                                    srclist.Insert(i + 1, "goto " + str2);
                                }
                                else
                                    Globals.MainOutMessage("script error, load fail: " + flname2 + " - " + str2);
                                calls++;
                            }
                        }
                    }
                }
                return calls;
            }

            void AssortDefines(TStringList srclist, TList rlist, ref string homestr)
            {
                for (int i = 0; i < srclist.Count; i++)
                {
                    string str = DelphiString.Trim(srclist[i]);
                    if (str != "")
                    {
                        if (str[0] == '#')
                        {
                            if (CompareLStr(str, "#SETHOME", 8))
                            {
                                string str2 = GetValidStr3(str, out string data, new[] { ' ', '\t' });
                                homestr = DelphiString.Trim(str2);
                                srclist[i] = "";
                            }
                            if (CompareLStr(str, "#DEFINE", 7))
                            {
                                str = GetValidStr3(str, out string data, new[] { ' ', '\t' });
                                str = GetValidStr3(str, out string defname, new[] { ' ', '\t' });
                                str = GetValidStr3(str, out string defcontents, new[] { ' ', '\t' });

                                rlist.Add(new TDefineInfo
                                {
                                    defname = DelphiString.UpperCase(defname),
                                    defvalue = defcontents
                                });
                                srclist[i] = "";
                            }
                            if (CompareLStr(str, "#INCLUDE", 8))
                            {
                                string str2 = GetValidStr3(str, out string data, new[] { ' ', '\t' });
                                string newflname = DelphiString.Trim(str2);
                                newflname = Globals.EnvirDir + QUESTDEFINEDIR + newflname;
                                if (File.Exists(Compat.Ansi.RealPath(newflname)))
                                {
                                    var nlist = new TStringList();
                                    nlist.LoadFromFile(newflname);
                                    AssortDefines(nlist, rlist, ref homestr);
                                }
                                else
                                {
                                    Globals.MainOutMessage("script error, load fail: " + newflname);
                                }
                                srclist[i] = "";
                            }
                        }
                    }
                }
            }

            //1 轮：#CALL 展开
            for (int i = 0; i <= 100; i++)
                if (ApplyCallProcedure(strlist) == 0)
                    break;

            //2 轮：#DEFINE / #INCLUDE / #SETHOME
            var deflist = new TList();
            AssortDefines(strlist, deflist, ref taghomestr);

            deflist.Add(new TDefineInfo
            {
                defname = "@HOME",
                defvalue = taghomestr == "" ? "@main" : taghomestr
            });

            // 定义替换
            bool bobegin = false;
            for (int i = 0; i < strlist.Count; i++)
            {
                string str = DelphiString.Trim(strlist[i]);
                if (str != "")
                {
                    if (str[0] == '[')
                    {
                        bobegin = false;
                        continue;
                    }
                    if (str[0] == '#')
                    {
                        if (CompareLStr(str, "#IF", 3) || CompareLStr(str, "#ACT", 4) || CompareLStr(str, "#ELSEACT", 8))
                        {
                            bobegin = true;
                            continue;
                        }
                    }

                    if (bobegin)
                    {
                        for (int k = 0; k < deflist.Count; k++)
                        {
                            var pdef = (TDefineInfo)deflist[k];
                            for (int j = 0; j <= 9; j++)
                            {
                                // 【原文】在 UpperCase(str) 里找位置，却拿原 str 切片
                                int n = DelphiString.UpperCase(str).IndexOf(pdef.defname, StringComparison.Ordinal) + 1;
                                if (n > 0)
                                {
                                    string src1 = DelphiString.Copy(str, 1, n - 1);
                                    string src2 = DelphiString.Copy(str, n + pdef.defname.Length, 256);
                                    str = src1 + pdef.defvalue + src2;
                                    strlist[i] = str;
                                }
                                else
                                {
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            //3 轮：逐行状态机
            TQuestRecord pquest = null;
            TSayingRecord psay = null;
            TSayingProcedure psayproc = null;
            reqidx = 0;

            for (int i = 0; i < strlist.Count; i++)
            {
                string str = DelphiString.Trim(strlist[i]);
                if (str == "") continue;
                if (str[0] == ';') continue;
                if (str[0] == '/') continue;

                // 商人配置行
                if (step == 0 && bomarket)
                {
                    if (str[0] == '%')
                    {
                        string s = DelphiString.Copy(str, 2, str.Length - 1);
                        int rate = Str_ToInt(s, -1);
                        if (rate >= 55)
                            ((TMerchant)npc).PriceRate = rate;
                        continue;
                    }
                    if (str[0] == '+')
                    {
                        string s = DelphiString.Copy(str, 2, str.Length - 1);
                        int stdmode = Str_ToInt(s, -1);
                        if (stdmode >= 0)
                            ((TMerchant)npc).DealGoods.Add(stdmode);
                        continue;
                    }
                }

                if (str[0] == '{')
                {
                    if (CompareLStr(str, "{Quest", 6))
                    {
                        string str2 = GetValidStr3(str, out string data, new[] { ' ', '}', '\t' });
                        GetValidStr3(str2, out data, new[] { ' ', '}', '\t' });
                        questnumber = Str_ToInt(data, 0);
                        pquest = NewQuest();
                        pquest.LocalNumber = questnumber;
                        questnumber++;
                        psay = null;
                        step = 1;
                    }
                    if (CompareLStr(str, "{~Quest", 6))
                    {
                        continue;
                    }
                }
                if (step == 1 && pquest != null)
                {
                    if (str[0] == '#')
                    {
                        string str2 = GetValidStr3(str, out string data, new[] { '=', ' ', '\t' });
                        string valstr = DelphiString.Trim(str2);
                        pquest.BoRequire = true;
                        if (CompareLStr(str, "#IF", 3))
                        {
                            ArrestStringEx(str, "[", "]", out string idxstr);
                            if (reqidx < TQuestRecord.MAXREQUIRE)
                                pquest.QuestRequireArr[reqidx].CheckIndex = (ushort)Str_ToInt(idxstr, 0);
                            GetValidStr3(str2, out valstr, new[] { '=', ' ', '\t' });
                            int n = Str_ToInt(valstr, 0);
                            if (n != 0) n = 1;
                            if (reqidx < TQuestRecord.MAXREQUIRE)
                                pquest.QuestRequireArr[reqidx].CheckValue = (byte)n;
                        }
                        if (CompareLStr(str, "#RAND", 5))
                        {
                            if (reqidx < TQuestRecord.MAXREQUIRE)
                                pquest.QuestRequireArr[reqidx].RandomCount = Str_ToInt(valstr, 0);
                        }
                        continue;
                    }
                }

                if (str[0] == '[')
                {
                    step = 10;
                    if (pquest == null)
                    {
                        pquest = NewQuest();
                        pquest.LocalNumber = questnumber;
                    }

                    if (psayproc != null)
                    {
                        AddAvailableCommands(psayproc.Saying, psayproc.AvailableCommands);
                        AddAvailableCommands(psayproc.ElseSaying, psayproc.AvailableCommands);
                    }

                    if (DelphiString.CompareText(str, "[Goods]") == 0)
                    {
                        step = 20;
                        continue;
                    }

                    ArrestStringEx(str, "[", "]", out string stepstr);
                    psay = new TSayingRecord { Title = stepstr, Procs = new TList() };
                    psayproc = new TSayingProcedure
                    {
                        ConditionList = new TList(),
                        ActionList = new TList(),
                        ElseActionList = new TList(),
                        AvailableCommands = new TStringList(),
                        Saying = "",
                        ElseSaying = ""
                    };
                    psay.Procs.Add(psayproc);
                    pquest.SayingList.Add(psay);
                    continue;
                }

                if (pquest != null && psay != null)
                {
                    if (step >= 10 && step < 20)
                    {
                        if (str[0] == '#')
                        {
                            if (DelphiString.CompareText(str, "#IF") == 0)
                            {
                                if (psayproc.ConditionList.Count > 0 || psayproc.Saying != "")
                                {
                                    psayproc = new TSayingProcedure
                                    {
                                        ConditionList = new TList(),
                                        ActionList = new TList(),
                                        ElseActionList = new TList(),
                                        AvailableCommands = new TStringList(),
                                        Saying = "",
                                        ElseSaying = ""
                                    };
                                    psay.Procs.Add(psayproc);
                                }
                                step = 11;
                            }
                            if (DelphiString.CompareText(str, "#ACT") == 0) step = 12;
                            if (DelphiString.CompareText(str, "#SAY") == 0) step = 10;
                            if (DelphiString.CompareText(str, "#ELSEACT") == 0) step = 13;
                            if (DelphiString.CompareText(str, "#ELSESAY") == 0) step = 14;
                            continue;
                        }
                    }

                    if (step == 10 && psayproc != null)
                    {
                        psayproc.Saying = psayproc.Saying + MudUtil.ReplaceNewLine(str);
                        if (!TAIWANVERSION)
                            psayproc.Saying = ReplaceChar(psayproc.Saying, '\\', (char)0x0A);
                        npc.ActivateNpcUtilitys(psayproc.Saying);
                    }
                    if (step == 11)
                    {
                        var pqcon = new TQuestConditionInfo();
                        if (DecodeConditionStr(DelphiString.Trim(str), pqcon))
                            psayproc.ConditionList.Add(pqcon);
                        else
                            Globals.MainOutMessage("script error: " + str + " line:" + i + " : " + flname);
                    }
                    if (step == 12)
                    {
                        var pqact = new TQuestActionInfo();
                        if (DecodeActionStr(DelphiString.Trim(str), pqact))
                            psayproc.ActionList.Add(pqact);
                        else
                            Globals.MainOutMessage("script error: " + str + " line:" + i + " : " + flname);
                    }
                    if (step == 13)
                    {
                        var pqact = new TQuestActionInfo();
                        if (DecodeActionStr(DelphiString.Trim(str), pqact))
                            psayproc.ElseActionList.Add(pqact);
                        else
                            Globals.MainOutMessage("script error: " + str + " line:" + i + " : " + flname);
                    }
                    if (step == 14)
                    {
                        psayproc.ElseSaying = psayproc.ElseSaying + MudUtil.ReplaceNewLine(str);
                        if (!TAIWANVERSION)
                            psayproc.ElseSaying = ReplaceChar(psayproc.ElseSaying, '\\', (char)0x0A);
                        npc.ActivateNpcUtilitys(psayproc.ElseSaying);
                    }
                }

                if (step == 20 && bomarket)
                {
                    str = GetValidStrCap(str, out string itmname, new[] { ' ', '\t' });
                    str = GetValidStrCap(str, out string scount, new[] { ' ', '\t' });
                    str = GetValidStrCap(str, out string shour, new[] { ' ', '\t' });

                    if (itmname != "" && shour != "")
                    {
                        if (itmname[0] == '"')
                        {
                            ArrestStringEx(itmname, "\"", "\"", out string q);
                            itmname = q;
                        }
                        var pp = new TMarketProduct
                        {
                            Count = Str_ToInt(scount, 1),
                            ZenHour = Str_ToInt(shour, 1)
                        };
                        pp.GoodsName.Value = itmname;
                        // 首次加载时让商品立刻到补货时间
                        pp.ZenTime = (uint)(GetTickCount() - (uint)pp.ZenHour * 60u * 60u * 1000u);

                        ((TMerchant)npc).ProductList.Add(pp);
                    }
                }
            }

            return 1;
        }

        /// <summary>LoadNpcDef（1990）。</summary>
        public static int LoadNpcDef(TNormNpc npc, string basedir, string npcname)
        {
            if (basedir == "") basedir = NPCDEFDIR;
            return LoadMarketDef(npc, basedir, npcname, false);
        }
    }
}
