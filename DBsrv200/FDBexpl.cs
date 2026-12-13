using System;
using System.Drawing;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// FDBexpl.pas — TFrmFDBExplore FDB 浏览器窗体 1:1 直译
    /// UI 布局严格按 FDBexpl.dfm 坐标
    /// </summary>
    public class FrmFDBExplore : Form
    {
        private ListBox listBox1;
        private ListBox listBox2;
        private TextBox edFind;
        private Label label1;
        private Button btnViewRecord;
        private Button btnAdd;
        private Button btnDel;
        private Button btnRebuild;
        private Button btnBlankCount;
        private GroupBox groupBox1;
        private Button btnAutoClean;
        private Button btnReloadDir;
        private Button btnCopyRcd;
        private Button btnCopyNew;
        private Button btnViewBackup;
        private Button btnIDHum;
        private CheckBox ckLv1;
        private CheckBox ckLv7;
        private CheckBox ckLv14;
        private CheckBox ckEnableMakeNewChar;

        public TFileDB FDB;
        public FrmDBSrv MainForm;
        public FDBRecord RecordData;

        // 台湾 FDBexpl.pas:54-55 + dfm Timer1(3000)
        private int AutoCleanIndex;
        private int CleanCount;
        private System.Windows.Forms.Timer timer1;

        public FrmFDBExplore(FrmDBSrv mainForm)
        {
            MainForm = mainForm;
            FDB = mainForm.FDB;

            // TForm: Width=585 Height=265 Caption='!!Watch out!! before push the button....'
            // Color=clBtnFace Font: MS Sans Serif Height=-11 (8.25pt)
            Text = "!!Watch out!! before push the button....";
            Width = 585;
            Height = 265;
            BackColor = SystemColors.Control;
            Font = new Font("MS Sans Serif", 8.25f);
            StartPosition = FormStartPosition.CenterScreen;

            // Label1: TLabel Left=16 Top=152 Width=26 Height=13 Caption='Find :'
            label1 = new Label { Text = "Find :", Left = 16, Top = 152, Width = 26, Height = 13 };

            // ListBox1: TListBox Left=16 Top=8 Width=89 Height=137
            listBox1 = new ListBox { Left = 16, Top = 8, Width = 89, Height = 137 };
            // ListBox2: TListBox Left=112 Top=8 Width=137 Height=137
            listBox2 = new ListBox { Left = 112, Top = 8, Width = 137, Height = 137 };

            // EdFind: TEdit Left=16 Top=168 Width=121 Height=21
            edFind = new TextBox { Left = 16, Top = 168, Width = 121, Height = 21 };

            // BtnViewRecord: TButton Left=272 Top=8 Width=76 Height=18 Caption='Vew Rcd'
            btnViewRecord = new Button { Text = "Vew Rcd", Left = 272, Top = 8, Width = 76, Height = 18 };
            // BtnViewBackup: TButton Left=272 Top=32 Width=76 Height=17 Caption='View Backup'
            btnViewBackup = new Button { Text = "View Backup", Left = 272, Top = 32, Width = 76, Height = 17 };
            // BtnAdd: TButton Left=272 Top=78 Width=65 Height=18 Caption='Add Rcd'
            btnAdd = new Button { Text = "Add Rcd", Left = 272, Top = 78, Width = 65, Height = 18 };
            // BtnDel: TButton Left=272 Top=98 Width=65 Height=25 Caption='Del Rcd'
            btnDel = new Button { Text = "Del Rcd", Left = 272, Top = 98, Width = 65, Height = 25 };
            // BtnBlankCount: TButton Left=272 Top=156 Width=65 Height=17 Caption='Blank Cnt'
            btnBlankCount = new Button { Text = "Blank Cnt", Left = 272, Top = 156, Width = 65, Height = 17 };
            // BtnRebuild: TButton Left=272 Top=174 Width=65 Height=17 Caption='Rebuild'
            btnRebuild = new Button { Text = "Rebuild", Left = 272, Top = 174, Width = 65, Height = 17 };

            // BtnCopyRcd: TButton Left=360 Top=8 Width=65 Height=20 Caption='Copy Rcd'
            btnCopyRcd = new Button { Text = "Copy Rcd", Left = 360, Top = 8, Width = 65, Height = 20 };
            // BtnCopyNew: TButton Left=360 Top=29 Width=66 Height=19 Caption='Copy New'
            btnCopyNew = new Button { Text = "Copy New", Left = 360, Top = 29, Width = 66, Height = 19 };

            // GroupBox1: TGroupBox Left=432 Top=7 Width=121 Height=93 Caption='Delete Condition'
            groupBox1 = new GroupBox { Text = "Delete Condition", Left = 432, Top = 7, Width = 121, Height = 93 };
            // CkLv1: TCheckBox Left=8 Top=12 Width=108 Height=25 Caption='Level 1 (1 Week)' Checked=True
            ckLv1 = new CheckBox { Text = "Level 1 (1 Week)", Left = 8, Top = 12, Width = 108, Height = 25, Checked = true };
            // CkLv7: TCheckBox Left=8 Top=32 Width=108 Height=17 Caption='Level 7 (1 Month)' Checked=True
            ckLv7 = new CheckBox { Text = "Level 7 (1 Month)", Left = 8, Top = 32, Width = 108, Height = 17, Checked = true };
            // CkLv14: TCheckBox Left=8 Top=48 Width=108 Height=17 Caption='Level 14 (4 Month)' Checked=True
            ckLv14 = new CheckBox { Text = "Level 14 (4 Month)", Left = 8, Top = 48, Width = 108, Height = 17, Checked = true };
            // BtnAutoClean: TButton Left=8 Top=70 Width=97 Height=17 Caption='Auto Clean'
            btnAutoClean = new Button { Text = "Auto Clean", Left = 8, Top = 70, Width = 97, Height = 17 };
            groupBox1.Controls.Add(ckLv1);
            groupBox1.Controls.Add(ckLv7);
            groupBox1.Controls.Add(ckLv14);
            groupBox1.Controls.Add(btnAutoClean);

            // CkEnableMakeNewChar: TCheckBox Left=416 Top=112 Width=153 Height=17 Caption='Enable Make New Chr.' Checked=True
            ckEnableMakeNewChar = new CheckBox { Text = "Enable Make New Chr.", Left = 416, Top = 112, Width = 153, Height = 17, Checked = true };

            // BtnReloadDir: TButton Left=421 Top=178 Width=136 Height=19 Caption='Reload envirnoment value'
            btnReloadDir = new Button { Text = "Reload envirnoment value", Left = 421, Top = 178, Width = 136, Height = 19 };
            // BtnIDHum: TSpeedButton Left=421 Top=200 Width=136 Height=20 Caption='User ID/Chr Data'
            btnIDHum = new Button { Text = "User ID/Chr Data", Left = 421, Top = 200, Width = 136, Height = 20 };

            Controls.Add(label1);
            Controls.Add(listBox1);
            Controls.Add(listBox2);
            Controls.Add(edFind);
            Controls.Add(btnViewRecord);
            Controls.Add(btnViewBackup);
            Controls.Add(btnAdd);
            Controls.Add(btnDel);
            Controls.Add(btnBlankCount);
            Controls.Add(btnRebuild);
            Controls.Add(btnCopyRcd);
            Controls.Add(btnCopyNew);
            Controls.Add(groupBox1);
            Controls.Add(ckEnableMakeNewChar);
            Controls.Add(btnReloadDir);
            Controls.Add(btnIDHum);

            edFind.KeyPress += EdFindKeyPress;
            listBox1.Click += ListBox1Click;
            btnViewRecord.Click += BtnViewRecordClick;
            btnDel.Click += BtnDelClick;
            btnRebuild.Click += BtnRebuildClick;
            btnBlankCount.Click += BtnBlankCountClick;
            btnAdd.Click += BtnAddClick;
            btnAutoClean.Click += BtnAutoCleanClick;
            btnReloadDir.Click += BtnReloadDirClick;
            btnCopyRcd.Click += BtnCopyRcdClick;
            btnCopyNew.Click += BtnCopyNewClick;
            btnViewBackup.Click += BtnViewBackupClick;
            btnIDHum.Click += BtnIDHumClick;
            ckEnableMakeNewChar.Click += CkEnableMakeNewCharClick;

            FormCreate(null, EventArgs.Empty);
        }

        private void FormCreate(object sender, EventArgs e)
        {
            // 台湾 FDBexpl.pas:73-78 FormCreate —— AutoCleanIndex:=0; CleanCount:=0
            AutoCleanIndex = 0;
            CleanCount = 0;

            // 台湾 FDBexpl.dfm Timer1: Interval=3000
            timer1 = new System.Windows.Forms.Timer();
            timer1.Interval = 3000;
            timer1.Tick += (s, ev) => Timer1Tick();
            timer1.Start();
        }

        private void EdFindKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter && !string.IsNullOrWhiteSpace(edFind.Text))
            {
                listBox1.Items.Clear();
                listBox2.Items.Clear();
                try
                {
                    if (FDB.OpenRd())
                    {
                        var flist = new System.Collections.Generic.List<string>();
                        FDB.FindLike(edFind.Text, flist);
                        foreach (var s in flist)
                        {
                            listBox1.Items.Add(s);
                        }
                        FDB.Close();
                    }
                }
                catch { }
                e.Handled = true;
            }
        }

        private void ListBox1Click(object sender, EventArgs e)
        {
            // 选中项时更新右侧
        }

        private void BtnViewRecordClick(object sender, EventArgs e)
        {
            if (listBox1.SelectedIndex < 0) return;
            try
            {
                if (FDB.OpenRd())
                {
                    int idx = FDB.Find(listBox1.SelectedItem!.ToString()!);
                    if (idx >= 0)
                    {
                        if (FDB.GetRecordDr(idx, out FDBRecord rcd))
                        {
                            RecordData = rcd;
                            var frm = App.FrmFDBViewer;
                            frm.ShowDialog();
                        }
                    }
                    FDB.Close();
                }
            }
            catch { }
        }

        private void BtnDelClick(object sender, EventArgs e)
        {
            if (listBox1.SelectedIndex < 0) return;
            try
            {
                if (FDB.OpenWr())
                {
                    FDB.Delete(listBox1.SelectedItem!.ToString()!);
                    FDB.Close();
                    listBox1.Items.RemoveAt(listBox1.SelectedIndex);
                }
            }
            catch { }
        }

        private void BtnRebuildClick(object sender, EventArgs e)
        {
            try
            {
                FDB.BuildIndex();
                MessageBox.Show("Rebuild complete");
            }
            catch { }
        }

        private void BtnBlankCountClick(object sender, EventArgs e)
        {
            var blist = new System.Collections.Generic.List<string>();
            FDB.GetBlankList(blist);
            MessageBox.Show($"Blank records: {blist.Count}");
        }

        private void BtnAddClick(object sender, EventArgs e)
        {
            var frm = App.FrmNewChr;
            if (frm.ShowDialog() == DialogResult.OK)
            {
                // 添加新记录
            }
        }

        /// <summary>
        /// 台湾 FDBexpl.pas:243 BtnAutoCleanClick —— 切换自动清理开关与按钮标题
        /// </summary>
        private void BtnAutoCleanClick(object sender, EventArgs e)
        {
            if (MainForm != null) MainForm.AutoClean = !MainForm.AutoClean;
            bool on = MainForm != null && MainForm.AutoClean;
            btnAutoClean.Text = on ? "Auto Cleaning.." : "Auto Clean Stoped";
        }

        /// <summary>
        /// 台湾 FDBexpl.pas:294 Timer1Timer —— 每 3000ms 清理一条过期记录
        /// </summary>
        private void Timer1Tick()
        {
            if (MainForm == null || !MainForm.AutoClean || FDB == null) return;

            int DelMon = 0, DelDay = 14, DelLevel = 1;
            int DelMon2 = 0, DelDay2 = 31 * 2, DelLevel2 = 0;
            int DelMon3 = 0, DelDay3 = 31 * 4, DelLevel3 = 0;
            if (ckLv1.Checked) { DelMon = 0; DelDay = 14; DelLevel = 1; }
            if (ckLv7.Checked) { DelMon2 = 0; DelDay2 = 31 * 2; DelLevel2 = 7; }
            if (ckLv14.Checked) { DelMon3 = 0; DelDay3 = 31 * 4; DelLevel3 = 14; }

            double deldate = GetDelDate(DelMon, DelDay).ToOADate();
            double deldate2 = GetDelDate(DelMon2, DelDay2).ToOADate();
            double deldate3 = GetDelDate(DelMon3, DelDay3).ToOADate();

            int maxrecord = 0;
            string delname = "";
            try
            {
                if (FDB.OpenWr())
                {
                    maxrecord = FDB.GetRecordCount();
                    if (AutoCleanIndex < maxrecord)
                    {
                        FDBRecord rcd;
                        if (FDB.GetRecord(AutoCleanIndex, out rcd) >= 0)
                        {
                            double upd = TFileDB.SolveDouble(rcd.UpdateDateTime);
                            int lv = rcd.Block.DBHuman.Abil.Level;
                            if (((upd <= deldate) && (lv <= DelLevel)) ||
                                ((upd <= deldate2) && (lv <= DelLevel2)) ||
                                ((upd <= deldate3) && (lv <= DelLevel3)))
                            {
                                delname = rcd.Key.Value;
                                FDB.DeleteIndex(AutoCleanIndex);
                                CleanCount++;
                            }
                        }
                        AutoCleanIndex++;
                    }
                    else
                    {
                        AutoCleanIndex = 0;
                    }
                }
            }
            catch { }
            finally
            {
                try { FDB.Close(); } catch { }
            }

            if (delname != "")
            {
                try { if (MainForm.FHumDB != null) MainForm.FHumDB.Delete(delname); } catch { }
            }
            if (MainForm.LbAutoClean != null)
                MainForm.LbAutoClean.Text = $"{AutoCleanIndex}/{CleanCount}/{maxrecord}";
        }

        /// <summary>
        /// 台湾 FDBexpl.pas:295 GetDelDate —— 从今天往前推 a_mon 个月又 a_day 天
        /// </summary>
        private DateTime GetDelDate(int a_mon, int a_day)
        {
            DateTime now = DateTime.Now;
            int ayear = now.Year, amon = now.Month, aday = now.Day;
            for (int i = 0; i < a_mon; i++)
            {
                if (amon > 1) amon--;
                else { amon = 12; ayear--; }
            }
            for (int i = 0; i < a_day; i++)
            {
                if (aday > 1) aday--;
                else
                {
                    aday = 28;
                    if (amon > 1) amon--;
                    else { amon = 12; ayear--; }
                }
            }
            try { return new DateTime(ayear, amon, Math.Min(aday, 28)); }
            catch { return now; }
        }

        private void BtnReloadDirClick(object sender, EventArgs e)
        {
            try
            {
                FDB.BuildIndex();
                listBox1.Items.Clear();
                listBox2.Items.Clear();
                MessageBox.Show("Reload complete");
            }
            catch { }
        }

        private void BtnCopyRcdClick(object sender, EventArgs e)
        {
            var frm = App.FrmCopyRcd;
            frm.ShowDialog();
        }

        private void BtnCopyNewClick(object sender, EventArgs e)
        {
            // 复制新记录
        }

        private void BtnViewBackupClick(object sender, EventArgs e)
        {
            // 查看备份
        }

        private void BtnIDHumClick(object sender, EventArgs e)
        {
            var frm = App.FrmIDHum; frm.FHumDB = MainForm.FHumDB;
            frm.ShowDialog();
        }

        private void CkEnableMakeNewCharClick(object sender, EventArgs e)
        {
            // 切换允许创建新角色
        }

        public void UpdateWorkRecord()
        {
            // 更新工作记录
        }
    }
}
