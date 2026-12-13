// =============================================================================
// 源文件: E:\台湾小火炬\GameOfMir\Source\Logsrv\EditUserInfo.pas  (cp949)
// 直译  : TFrmUserInfoEdit -> Logsrv.FrmUserInfoEdit
// 说明  : 编辑用户信息对话框。VCL 控件以 System.Windows.Forms 手写。
// =============================================================================
using System;
using System.Drawing;
using System.Windows.Forms;
using Logsrv.Common;
using Logsrv.Compat;

namespace Logsrv
{
    // FIdRcd / TUserInfo 现由 IDDB.cs 提供：FileIDDB.FIdRcd / FileIDDB.TUserInfo。

    /// <summary>
    /// TFrmUserInfoEdit 1:1 直译。
    /// </summary>
    public class FrmUserInfoEdit : Form
    {
        // ---- VCL 控件字段 (与 DFM 中对象一一对应) ----
        private Label label1;
        private TextBox edId;
        private Label label2;
        private TextBox edPasswd;
        private Label label3;
        private TextBox edUserName;
        private Label label4;
        private TextBox edBirthDay;
        private Label label5;
        private TextBox edPhone;
        private Button button1;
        private Button button2;
        private CheckBox ckFullEdit;
        private Label label9;
        private TextBox edSSNo;
        private Label label6;
        private Label label7;
        private TextBox edQuiz;
        private TextBox edAnswer;
        private Label label10;
        private Label label11;
        private TextBox edQuiz2;
        private TextBox edAnswer2;
        private Label label12;
        private TextBox edMobilePhone;
        private Label label13;
        private TextBox edMemo1;
        private Label label14;
        private TextBox edMemo2;
        private Label label8;
        private TextBox edEMail;

        public FrmUserInfoEdit()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            // ---- 窗体骨架（DFM: Width=316 Height=441 Caption='FrmUserInfoEdit'）----
            Text = "FrmUserInfoEdit";
            Width = 316;
            Height = 441;
            BackColor = SystemColors.Control;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;

            // Label1 (16,16,'ID') / EdId (80,16,121x21) Enabled=false MaxLength=10
            label1 = new Label { Text = "ID", Left = 16, Top = 16, Width = 11, Height = 13 };
            edId   = new TextBox { Left = 80, Top = 16, Width = 121, Height = 21, Enabled = false, MaxLength = 10 };

            // Label2 (16,40,'Passwd') / EdPasswd (80,40,121x21) MaxLength=10
            label2   = new Label { Text = "Passwd", Left = 16, Top = 40, Width = 37, Height = 13 };
            edPasswd = new TextBox { Left = 80, Top = 40, Width = 121, Height = 21, MaxLength = 10 };

            // Label3 (16,64,'UserName') / EdUserName (80,64,121x21) MaxLength=20
            label3     = new Label { Text = "UserName", Left = 16, Top = 64, Width = 50, Height = 13 };
            edUserName = new TextBox { Left = 80, Top = 64, Width = 121, Height = 21, MaxLength = 20 };

            // Label9 (16,88,'SSNo') / EdSSNo (80,88,121x21) MaxLength=14
            label9 = new Label { Text = "SSNo", Left = 16, Top = 88, Width = 28, Height = 13 };
            edSSNo = new TextBox { Left = 80, Top = 88, Width = 121, Height = 21, MaxLength = 14 };

            // Label4 (16,112,'BirthDay') / EdBirthDay (80,112,121x21) MaxLength=10
            label4     = new Label { Text = "BirthDay", Left = 16, Top = 112, Width = 40, Height = 13 };
            edBirthDay = new TextBox { Left = 80, Top = 112, Width = 121, Height = 21, MaxLength = 10 };

            // Label6 (16,136,'Quiz 1') / EdQuiz (80,136,209x21) MaxLength=20
            label6 = new Label { Text = "Quiz 1", Left = 16, Top = 136, Width = 30, Height = 13 };
            edQuiz = new TextBox { Left = 80, Top = 136, Width = 209, Height = 21, MaxLength = 20 };

            // Label7 (16,160,'Answer 1') / EdAnswer (80,160,209x21) MaxLength=12
            label7   = new Label { Text = "Answer 1", Left = 16, Top = 160, Width = 44, Height = 13 };
            edAnswer = new TextBox { Left = 80, Top = 160, Width = 209, Height = 21, MaxLength = 12 };

            // Label10 (16,184,'Quiz 2') / EdQuiz2 (80,184,209x21) MaxLength=20
            label10  = new Label { Text = "Quiz 2", Left = 16, Top = 184, Width = 30, Height = 13 };
            edQuiz2  = new TextBox { Left = 80, Top = 184, Width = 209, Height = 21, MaxLength = 20 };

            // Label11 (16,208,'Answer 2') / EdAnswer2 (80,208,209x21) MaxLength=12
            label11    = new Label { Text = "Answer 2", Left = 16, Top = 208, Width = 44, Height = 13 };
            edAnswer2  = new TextBox { Left = 80, Top = 208, Width = 209, Height = 21, MaxLength = 12 };

            // Label5 (16,232,'Phone') / EdPhone (80,232,121x21) MaxLength=14
            label5 = new Label { Text = "Phone", Left = 16, Top = 232, Width = 31, Height = 13 };
            edPhone = new TextBox { Left = 80, Top = 232, Width = 121, Height = 21, MaxLength = 14 };

            // Label12 (16,256,'Mobile P.') / EdMobilePhone (80,256,121x21) MaxLength=13
            label12        = new Label { Text = "Mobile P.", Left = 16, Top = 256, Width = 44, Height = 13 };
            edMobilePhone  = new TextBox { Left = 80, Top = 256, Width = 121, Height = 21, MaxLength = 13 };

            // Label13 (16,280,'Memo 1') / EdMemo1 (80,280,185x21) MaxLength=20
            label13 = new Label { Text = "Memo 1", Left = 16, Top = 280, Width = 38, Height = 13 };
            edMemo1 = new TextBox { Left = 80, Top = 280, Width = 185, Height = 21, MaxLength = 20 };

            // Label14 (16,304,'Memo 2') / EdMemo2 (80,304,185x21) MaxLength=20
            label14 = new Label { Text = "Memo 2", Left = 16, Top = 304, Width = 38, Height = 13 };
            edMemo2 = new TextBox { Left = 80, Top = 304, Width = 185, Height = 21, MaxLength = 20 };

            // Label8 (16,328,'E-Mail Addr') / EdEMail (80,328,209x21) MaxLength=40
            label8  = new Label { Text = "E-Mail Addr", Left = 16, Top = 328, Width = 54, Height = 13 };
            edEMail = new TextBox { Left = 80, Top = 328, Width = 209, Height = 21, MaxLength = 40 };

            // CkFullEdit (216,16,73x17) Caption='전체편집' OnClick=CkFullEditClick
            ckFullEdit = new CheckBox { Text = "전체편집", Left = 216, Top = 16, Width = 73, Height = 17 };
            ckFullEdit.CheckedChanged += (s, e) => CkFullEditClick(this);

            // Button1 (72,376,75x25) Caption='확인' ModalResult=1
            button1 = new Button { Text = "확인", Left = 72, Top = 376, Width = 75, Height = 25, DialogResult = DialogResult.OK };
            // Button2 (208,376,75x25) Caption='취소' ModalResult=2
            button2 = new Button { Text = "취소", Left = 208, Top = 376, Width = 75, Height = 25, DialogResult = DialogResult.Cancel };

            Controls.AddRange(new Control[] {
                label1, edId, label2, edPasswd, label3, edUserName, label4, edBirthDay,
                label5, edPhone, label9, edSSNo, label6, edQuiz, label7, edAnswer,
                label10, edQuiz2, label11, edAnswer2, label12, edMobilePhone,
                label13, edMemo1, label14, edMemo2, label8, edEMail,
                ckFullEdit, button1, button2
            });
            AcceptButton = button1;
            CancelButton = button2;
        }

        // ---- function Execute (var ircd: FIdRcd): Boolean ----
        public bool Execute(ref FileIDDB.FIdRcd ircd)
        {
            return ExecuteEdit(false, ref ircd);
        }

        // ---- function ExecuteEdit (bonew: Boolean; var ircd: FIdRcd): Boolean ----
        public bool ExecuteEdit(bool bonew, ref FileIDDB.FIdRcd ircd)
        {
            bool result = false;
            if (!bonew)
            {
                ckFullEdit.Enabled = true;
                ckFullEdit.Checked = false;
                CkFullEditClick(this);
                edId.Enabled = false;
            }
            else
            {
                ckFullEdit.Enabled = false;
                ckFullEdit.Checked = true;
                CkFullEditClick(this);
                edId.Enabled = true;
            }

            edId.Text          = ircd.Block.UInfo.LoginId.Value;
            edPasswd.Text      = ircd.Block.UInfo.Password.Value;
            edUserName.Text    = ircd.Block.UInfo.UserName.Value;
            edSSNo.Text        = ircd.Block.UInfo.SSNo.Value;
            edBirthDay.Text    = ircd.Block.UAdd.Birthday.Value;
            edQuiz.Text        = ircd.Block.UInfo.Quiz.Value;
            edAnswer.Text      = ircd.Block.UInfo.Answer.Value;
            edQuiz2.Text       = ircd.Block.UAdd.Quiz2.Value;
            edAnswer2.Text     = ircd.Block.UAdd.Answer2.Value;
            edPhone.Text       = ircd.Block.UInfo.Phone.Value;
            edMobilePhone.Text = ircd.Block.UAdd.MobilePhone.Value;
            edMemo1.Text       = ircd.Block.UAdd.Memo1.Value;
            edMemo2.Text       = ircd.Block.UAdd.Memo2.Value;
            edEMail.Text       = ircd.Block.UInfo.EMail.Value;

            if (ShowDialog() == DialogResult.OK)
            {
                if (bonew)
                {
                    FileIDDB.TUserInfo blk = ircd.Block;
                    blk.UInfo.LoginId.Value = edId.Text;
                    ircd.Block = blk;
                }
                {
                    FileIDDB.TUserInfo blk = ircd.Block;
                    blk.UInfo.Password.Value   = edPasswd.Text;
                    blk.UInfo.UserName.Value    = edUserName.Text;
                    blk.UInfo.SSNo.Value       = edSSNo.Text;
                    blk.UAdd.Birthday.Value    = edBirthDay.Text;
                    blk.UInfo.Quiz.Value       = edQuiz.Text;
                    blk.UInfo.Answer.Value     = edAnswer.Text;
                    blk.UAdd.Quiz2.Value        = edQuiz2.Text;
                    blk.UAdd.Answer2.Value      = edAnswer2.Text;
                    blk.UInfo.Phone.Value       = edPhone.Text;
                    blk.UAdd.MobilePhone.Value  = edMobilePhone.Text;
                    blk.UAdd.Memo1.Value        = edMemo1.Text;
                    blk.UAdd.Memo2.Value        = edMemo2.Text;
                    blk.UInfo.EMail.Value       = edEMail.Text;
                    ircd.Block = blk;
                }
                result = true;
            }

            return result;
        }

        // ---- procedure TFrmUserInfoEdit.CkFullEditClick(Sender: TObject) ----
        public void CkFullEditClick(object sender)
        {
            bool flag = ckFullEdit.Checked;
            edUserName.Enabled    = flag;
            edSSNo.Enabled        = flag;
            edBirthDay.Enabled    = flag;
            edQuiz.Enabled        = flag;
            edAnswer.Enabled      = flag;
            edQuiz2.Enabled       = flag;
            edAnswer2.Enabled    = flag;
            edPhone.Enabled       = flag;
            edMobilePhone.Enabled = flag;
            edMemo1.Enabled       = flag;
            edMemo2.Enabled       = flag;
            edEMail.Enabled       = flag;
        }
    }
}
