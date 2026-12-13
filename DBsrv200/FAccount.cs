using System;
using System.Windows.Forms;

namespace DBServer
{
    /// <summary>
    /// FAccount.pas — TFrmAccountForm 点卡账号编辑窗体
    /// </summary>
    public class FrmAccountForm : Form
    {
        private TextBox edId, edChrName, edOwner, edDupCount, edYear, edMon, edDay, edCount, edMemo;
        private ComboBox cbFeeMode;

        public static bool Execute(ref TFileFeeDB.TFeeInfo feeInfo)
        {
            var dlg = App.FrmAccountForm; dlg.DialogResult = DialogResult.None;
            {
                dlg.edId.Text = feeInfo.UserKey.Value;
                dlg.edChrName.Text = feeInfo.GroupKey.Value;
                dlg.edOwner.Text = feeInfo.OwnerName.Value;
                dlg.cbFeeMode.SelectedIndex = feeInfo.AccountMode;
                dlg.edDupCount.Text = feeInfo.DupCount.ToString();
                var dt = DateTime.FromOADate(TFileDB.SolveDouble(feeInfo.EntryDate));
                dlg.edYear.Text = dt.Year.ToString();
                dlg.edMon.Text = dt.Month.ToString();
                dlg.edDay.Text = dt.Day.ToString();
                dlg.edCount.Text = feeInfo.NCount.ToString();
                dlg.edMemo.Text = feeInfo.Memo.Value;

                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    feeInfo.UserKey.Value = dlg.edId.Text.Trim();
                    feeInfo.GroupKey.Value = dlg.edChrName.Text.Trim();
                    feeInfo.OwnerName.Value = dlg.edOwner.Text.Trim();
                    feeInfo.AccountMode = (byte)dlg.cbFeeMode.SelectedIndex;
                    feeInfo.DupCount = (ushort)DBServer.Common.HUtil32.Str_ToInt(dlg.edDupCount.Text, 1);
                    feeInfo.NCount = DBServer.Common.HUtil32.Str_ToInt(dlg.edCount.Text, 0);
                    feeInfo.Memo.Value = dlg.edMemo.Text;
                    return true;
                }
                return false;
            }
        }

        public FrmAccountForm()
        {
            // --- TForm: 406 x 282, poScreenCenter ---
            Text = "계정 추가/변경   (F1: 확인,  ESC: 취소)";
            Width = 406;
            Height = 282;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = System.Drawing.SystemColors.Control;
            KeyPreview = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            // --- 12 个 TLabel (按 DFM 坐标) ---
            Label label1 = new Label { Text = "아이디 / IP", Left = 44, Top = 24, Width = 65, Height = 13 };
            Label label2 = new Label { Text = "캐릭이름/상호명", Left = 12, Top = 48, Width = 97, Height = 13 };
            Label label3 = new Label { Text = "요금방식", Left = 56, Top = 96, Width = 52, Height = 13 };
            Label label4 = new Label { Text = "등록일", Left = 68, Top = 120, Width = 39, Height = 13 };
            Label label5 = new Label { Text = "년", Left = 168, Top = 120, Width = 13, Height = 13 };
            Label label6 = new Label { Text = "월", Left = 212, Top = 120, Width = 13, Height = 13 };
            Label label7 = new Label { Text = "일", Left = 256, Top = 120, Width = 13, Height = 13 };
            Label label8 = new Label { Text = "등록량", Left = 68, Top = 144, Width = 39, Height = 13 };
            Label label9 = new Label { Text = "일분", Left = 196, Top = 144, Width = 26, Height = 13 };
            Label label10 = new Label { Text = "메모", Left = 80, Top = 168, Width = 26, Height = 13 };
            Label label11 = new Label { Text = "PC방 대표", Left = 56, Top = 72, Width = 61, Height = 13 };
            Label label12 = new Label { Text = "중복접속", Left = 256, Top = 96, Width = 52, Height = 13 };

            // --- TEdit / TComboBox ---
            edId = new TextBox { Left = 120, Top = 20, Width = 121, Height = 21, Enabled = false, MaxLength = 15 };
            edChrName = new TextBox { Left = 120, Top = 44, Width = 217, Height = 21, Enabled = false, MaxLength = 20 };
            edOwner = new TextBox { Left = 120, Top = 68, Width = 77, Height = 21, MaxLength = 10 };
            cbFeeMode = new ComboBox { Left = 120, Top = 92, Width = 121, Height = 21, DropDownStyle = ComboBoxStyle.DropDownList };
            cbFeeMode.Items.AddRange(new object[] { "무료", "정액제", "종량제" });
            edDupCount = new TextBox { Left = 312, Top = 92, Width = 37, Height = 21 };
            edYear = new TextBox { Left = 120, Top = 116, Width = 45, Height = 21, MaxLength = 4 };
            edMon = new TextBox { Left = 184, Top = 116, Width = 25, Height = 21, MaxLength = 2 };
            edDay = new TextBox { Left = 228, Top = 116, Width = 25, Height = 21, MaxLength = 2 };
            edCount = new TextBox { Left = 120, Top = 140, Width = 69, Height = 21, MaxLength = 6 };
            edMemo = new TextBox { Left = 120, Top = 164, Width = 253, Height = 21, MaxLength = 20 };

            // --- TButton ---
            Button button1 = new Button { Text = "확인 (F1)", Left = 148, Top = 212, Width = 85, Height = 25, DialogResult = DialogResult.OK };
            Button button2 = new Button { Text = "취소 (ESC)", Left = 268, Top = 212, Width = 85, Height = 25, DialogResult = DialogResult.Cancel };

            Controls.AddRange(new Control[] {
                label1, label2, label3, label4, label5, label6, label7, label8, label9, label10, label11, label12,
                edId, edChrName, edOwner, cbFeeMode, edDupCount, edYear, edMon, edDay, edCount, edMemo,
                button1, button2
            });
            AcceptButton = button1;
            CancelButton = button2;
        }
    }
}
