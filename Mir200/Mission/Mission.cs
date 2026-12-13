using System.IO;
using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// Mission.pas 14-61：TMission。
    /// 【事实】原文的 LoadMissionFile 只把文件读进内存就丢弃（没有解析），Run 也是空函数；
    /// 这里照抄为「只验证文件可读」。
    /// </summary>
    public class TMission
    {
        public const string MISSIONBASE = ".\\MissionBase\\";

        public string MissionName = "";
        public bool BoPlay;

        public TMission(string mission)
        {
            BoPlay = false;
            MissionName = mission;
            string flname = MISSIONBASE + mission + ".txt";
            if (File.Exists(Compat.Ansi.RealPath(flname)))
                if (LoadMissionFile(flname))
                    BoPlay = true;
        }

        private bool LoadMissionFile(string flname)
        {
            var strlist = new TStringList();
            strlist.LoadFromFile(flname);
            return true;
        }

        public void Run()
        {
            // 【原文】空实现
        }
    }
}
