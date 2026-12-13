// ============================================================================
// FrmFindId.pas （cp950 编码） -> C# .NET 9 WinForms 1:1 直译
//   unit FrmFindId;  TFrmFindUserId（查找账号对话框）
// 对应 Delphi 单元: Source\Logsrv\FrmFindId.pas
//
// 【跨单元全局量（LMain.cs / IDDB.cs / MasSock.cs / EditUserInfo.cs 已提供）】
//   LMain.FIDDB          : FileIDDB（原 FIdDb，dynamic 持有，这里强转回 FileIDDB）
//   FileIDDB.FIdRcd      : IDDB.pas 记录（嵌套类型）
//   LMain.FrmMasSoc      : MasSock.LoadServerAddrs()
//   FrmUserInfoEdit      : EditUserInfo.pas（new 实例后调 Execute / ExecuteEdit）
//   LMain.FrmMain        : WriteLog(cmd, ue, ua)；Memo1 经 dynamic 访问
// ============================================================================
using System;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;

namespace Logsrv
{
    /// <summary>
    /// FrmFindId.pas — TFrmFindUserId（查找账号对话框）。
    /// 控件：IdGrid(TStringGrid→DataGridView)、Panel1、EdFindId、Label1、
    ///       BtnFindAll、Button1(LoadServerAddrs)、BtnEdit、Button2(新建账号)。
    /// </summary>
    public class FrmFindUserId : Form
    {
        private DataGridView idGrid;
        private Panel panel1;
        private TextBox edFindId;
        private Label label1;
        private Button btnFindAll;
        private Button button1;
        private Button btnEdit;
        private Button button2;

        public FrmFindUserId()
        {
            // ---- 窗体骨架（对齐 FrmFindId.dfm）：Width=764 Height=200 Caption='Find ID tool' ----
            Text = "Find ID tool";
            Width = 764;
            Height = 200;
            StartPosition = FormStartPosition.CenterParent;

            // ---- Panel1 : TPanel alBottom，Height=38，BevelOuter=bvNone，Caption=' ' ----
            panel1 = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 38,
                BorderStyle = BorderStyle.None,
                Text = " ",
            };
            label1 = new Label { Text = "Find ID", Left = 16, Top = 12 };
            edFindId = new TextBox { Left = 64, Top = 8, Width = 121 };
            btnFindAll = new Button { Text = "Find", Left = 192, Top = 8, Width = 57, Height = 21 };
            btnEdit = new Button { Text = "Edit", Left = 288, Top = 8, Width = 75, Height = 21 };
            button2 = new Button { Text = "Add", Left = 376, Top = 8, Width = 75, Height = 21 };
            button1 = new Button { Text = "Reload Addrs", Left = 642, Top = 10, Width = 75, Height = 21 };
            panel1.Controls.AddRange(new Control[] { label1, edFindId, btnFindAll, btnEdit, button2, button1 });

            // ---- IdGrid : TStringGrid alClient，ColCount=16，ColWidths 按 DFM ----
            idGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                ReadOnly = true,
                BackgroundColor = System.Drawing.SystemColors.Window,
            };
            idGrid.RowTemplate.Height = 20;   // DefaultRowHeight = 20
            int[] colWidths = { 64, 64, 71, 91, 89, 150, 141, 169, 170, 83, 90, 72, 76, 182, 159, 218 };
            for (int c = 0; c < 16; c++)
                idGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = colWidths[c] });

            // Dock 顺序：先 Add Bottom(Panel1) 再 Add Fill(IdGrid)
            Controls.Add(panel1);
            Controls.Add(idGrid);

            // ---- 事件挂钩 ----
            Load += (s, e) => FormCreate();
            edFindId.KeyPress += EdFindIdKeyPress;
            btnFindAll.Click += BtnFindAllClick;
            button1.Click += Button1Click;
            btnEdit.Click += BtnEditClick;
            button2.Click += Button2Click;
            idGrid.DoubleClick += BtnEditClick;   // OnDblClick = BtnEditClick
        }

        // procedure TFrmFindUserId.FormCreate(Sender: TObject);
        private void FormCreate()
        {
            idGrid.RowCount = 2;
            idGrid[0, 0].Value = "ID";
            idGrid[1, 0].Value = "Passwd";
            idGrid[2, 0].Value = "UserName";
            idGrid[3, 0].Value = "SSNo";
            idGrid[4, 0].Value = "Birthday";
            idGrid[5, 0].Value = "Quiz1";
            idGrid[6, 0].Value = "Answer1";
            idGrid[7, 0].Value = "Quiz2";
            idGrid[8, 0].Value = "Answer2";
            idGrid[9, 0].Value = "Phone";
            idGrid[10, 0].Value = "MobilePhone";
            idGrid[11, 0].Value = "Memo-1";
            idGrid[12, 0].Value = "Memo-2";
            idGrid[13, 0].Value = "Create Date";
            idGrid[14, 0].Value = "Latest Access";
            idGrid[15, 0].Value = "E-Mail";
            // FixedRows := 1 —— 第 0 行固定为表头
            if (idGrid.Rows.Count > 0) idGrid.Rows[0].Frozen = true;
        }

        // function TFrmFindUserId.MakeHumStr(nrow: integer; rcd: FIdRcd): string;
        private void MakeHumStr(int nrow, FileIDDB.FIdRcd rcd)
        {
            int n;
            if (nrow <= 0)
            {
                idGrid.RowCount = idGrid.RowCount + 1;
                idGrid.Rows[0].Frozen = true;   // FixedRows := 1
                n = idGrid.RowCount - 1;
            }
            else
            {
                n = nrow;
            }
            idGrid[0, n].Value = rcd.Block.UInfo.LoginId.Value;
            idGrid[1, n].Value = rcd.Block.UInfo.Password.Value;
            idGrid[2, n].Value = rcd.Block.UInfo.UserName.Value;
            idGrid[3, n].Value = rcd.Block.UInfo.SSNo.Value;
            idGrid[4, n].Value = rcd.Block.UAdd.Birthday.Value;
            idGrid[5, n].Value = rcd.Block.UInfo.Quiz.Value;
            idGrid[6, n].Value = rcd.Block.UInfo.Answer.Value;
            idGrid[7, n].Value = rcd.Block.UAdd.Quiz2.Value;
            idGrid[8, n].Value = rcd.Block.UAdd.Answer2.Value;
            idGrid[9, n].Value = rcd.Block.UInfo.Phone.Value;
            idGrid[10, n].Value = rcd.Block.UAdd.MobilePhone.Value;
            idGrid[11, n].Value = rcd.Block.UAdd.Memo1.Value;
            idGrid[12, n].Value = rcd.Block.UAdd.Memo2.Value;
            idGrid[13, n].Value = DelphiSys.DateTimeToStr(HUtil32.SolveDouble(rcd.MakeRcdDateTime));
            idGrid[14, n].Value = DelphiSys.DateTimeToStr(HUtil32.SolveDouble(rcd.UpdateDateTime));
            idGrid[15, n].Value = rcd.Block.UInfo.EMail.Value;
        }

        // procedure TFrmFindUserId.EdFindIdKeyPress(Sender: TObject; var Key: Char);
        private void EdFindIdKeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)13)   // Key = #13
            {
                e.Handled = true;        // Key := #0
                idGrid.RowCount = 1;
                string uid = DelphiString.Trim(edFindId.Text);
                if (uid == "") return;
                FileIDDB db = (FileIDDB)LMain.FIDDB;
                try
                {
                    if (db != null && db.OpenWr())
                    {
                        int idx = db.Find(uid);
                        if (idx >= 0)
                        {
                            if (db.GetRecord(idx, out FileIDDB.FIdRcd ircd) >= 0)
                            {
                                MakeHumStr(-1, ircd);
                            }
                        }
                    }
                }
                finally
                {
                    db?.Close();
                }
            }
        }

        // procedure TFrmFindUserId.BtnFindAllClick(Sender: TObject);
        private void BtnFindAllClick(object sender, EventArgs e)
        {
            idGrid.RowCount = 1;
            string uid = DelphiString.Trim(edFindId.Text);
            if (uid == "") return;
            TStringList flist = new TStringList();
            FileIDDB db = (FileIDDB)LMain.FIDDB;
            try
            {
                if (db != null && db.OpenWr())
                {
                    db.FindLike(uid, flist);
                    for (int i = 0; i <= flist.Count - 1; i++)
                    {
                        int idx = (int)flist.Objects[i];
                        if (idx >= 0)
                        {
                            db.GetRecordDr(idx, out FileIDDB.FIdRcd ircd);
                            MakeHumStr(-1, ircd);
                        }
                    }
                }
            }
            finally
            {
                db?.Close();
            }
            // flist.Free; —— C# 由 GC 回收
        }

        // procedure TFrmFindUserId.Button1Click(Sender: TObject);
        private void Button1Click(object sender, EventArgs e)
        {
            LMain.FrmMasSoc?.LoadServerAddrs();
        }

        // procedure TFrmFindUserId.BtnEditClick(Sender: TObject);
        private void BtnEditClick(object sender, EventArgs e)
        {
            int n = idGrid.CurrentCell?.RowIndex ?? -1;
            if (n <= 0) return;
            string uid = idGrid[0, n].Value as string ?? "";
            if (uid == "") return;

            bool bosuccess = false;
            bool flag = false;
            FileIDDB.FIdRcd ircd = default;
            FileIDDB db = (FileIDDB)LMain.FIDDB;
            try
            {
                if (db != null && db.OpenRd())
                {
                    int idx = db.Find(uid);
                    if (idx >= 0)
                    {
                        if (db.GetRecord(idx, out ircd) >= 0)
                        {
                            flag = true;
                        }
                    }
                }
            }
            finally
            {
                db?.Close();
            }

            using (var editDlg = new FrmUserInfoEdit())
            {
                if (editDlg.Execute(ref ircd))
                {
                    try
                    {
                        FileIDDB db2 = (FileIDDB)LMain.FIDDB;
                        if (db2 != null && db2.OpenWr())
                        {
                            int idx = db2.Find(uid);
                            if (idx >= 0)
                            {
                                if (db2.SetRecord(idx, ircd))
                                {
                                    TUserEntryInfo ue = ircd.Block.UInfo;
                                    TUserEntryAddInfo ua = ircd.Block.UAdd;
                                    MakeHumStr(n, ircd);
                                    bosuccess = true;
                                }
                            }
                        }
                    }
                    finally
                    {
                        ((FileIDDB)LMain.FIDDB)?.Close();
                    }
                }
            }
            if (bosuccess)
                LMain.FrmMain.WriteLog("ch2", ircd.Block.UInfo, ircd.Block.UAdd);
        }

        // procedure TFrmFindUserId.Button2Click(Sender: TObject);
        private void Button2Click(object sender, EventArgs e)
        {
            FileIDDB.FIdRcd ircd = new FileIDDB.FIdRcd();   // FillChar 清零
            bool bosuccess = false;
            string uid = "";
            using (var editDlg = new FrmUserInfoEdit())
            {
                if (editDlg.ExecuteEdit(true, ref ircd))
                {
                    if (ircd.Block.UInfo.LoginId.Value != "")
                    {
                        uid = ircd.Block.UInfo.LoginId.Value;
                        ircd.Key.Value = uid;
                        FileIDDB db = (FileIDDB)LMain.FIDDB;
                        try
                        {
                            if (db != null && db.OpenWr())
                            {
                                int idx = db.Find(uid);
                                if (idx < 0)
                                {
                                    ircd.Key.Value = uid;
                                    if (ircd.Key.Value != "")
                                    {
                                        if (db.AddRecord(ircd))
                                            bosuccess = true;
                                    }
                                }
                            }
                        }
                        finally
                        {
                            db?.Close();
                        }
                    }
                }
            }
            if (bosuccess)
            {
                // TODO: LMain.Memo1 现为 private TextBox；经 dynamic 访问 Lines.Add（与原 Delphi 一致）
                dynamic fmMain = LMain.FrmMain;
                fmMain.Memo1.Lines.Add("Making id success : " + uid);
                LMain.FrmMain.WriteLog("ch2", ircd.Block.UInfo, ircd.Block.UAdd);
            }
        }
    }
}
