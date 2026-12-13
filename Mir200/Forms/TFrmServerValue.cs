using System;
using System.Drawing;
using System.Windows.Forms;
using Mir200.Common;

namespace Mir200.Forms
{
    /// <summary>
    /// FSrvValue.pas：TFrmServerValue（FSrvValue.dfm 1:1 控件布局）。
    /// 由 TFrmMain.Panel1DblClick 打开，确认后把限制值写回全局并落盘 !setup.txt。
    /// </summary>
    public class TFrmServerValue : Form
    {
        public NumericUpDown EHum, EMon, EZen, ESoc, EDec, ENpc;
        public NumericUpDown ESendBlock, ECheckBlock, EAvailableBlock, EGateLoad;
        public CheckBox CbViewHack, CkViewAdmfail;

        public TFrmServerValue()
        {
            // ---- 窗体（DFM: 397x229, bsDialog, poDesktopCenter）----
            Text = "Adjust Server Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(397, 229);
            Font = new Font("MS Sans Serif", 8.25f);

            int leftLabel = 40, leftEdit = 124, leftLabel2 = 208, leftEdit2 = 308;

            AddLabel("Hum Limit Time", leftLabel, 16);
            AddLabel("Mon Limit Time", leftLabel, 40);
            AddLabel("Zen Limit Time", leftLabel, 64);
            AddLabel("Soc Limit Time", leftLabel, 88);
            AddLabel("Dec Limit Time", leftLabel, 112);
            AddLabel("Npc Limit Time", leftLabel, 136);
            AddLabel("Socket Block Size", leftLabel2, 16);
            AddLabel("Check Block Size", leftLabel2, 40);
            AddLabel("Available Block", leftLabel2, 64);
            AddLabel("Gate Load Test (KB)", 200, 104);

            EHum = AddSpin(leftEdit, 13, 47);
            EMon = AddSpin(leftEdit, 37, 47);
            EZen = AddSpin(leftEdit, 61, 47);
            ESoc = AddSpin(leftEdit, 85, 47);
            EDec = AddSpin(leftEdit, 109, 47);
            ENpc = AddSpin(leftEdit, 133, 47);

            ESendBlock = AddSpin(leftEdit2, 13, 59);
            ECheckBlock = AddSpin(leftEdit2, 37, 59);
            EAvailableBlock = AddSpin(leftEdit2, 61, 59);
            EGateLoad = AddSpin(leftEdit2, 101, 71);

            // BitBtn1: bkOK
            var ok = new Button { Text = "OK", Left = 296, Top = 184, Width = 75, Height = 25 };
            ok.DialogResult = DialogResult.OK;
            Controls.Add(ok);
            AcceptButton = ok;

            CbViewHack = new CheckBox
            {
                Left = 40, Top = 176, Width = 129, Height = 17,
                Text = "View 1100X message", Checked = true,
            };
            Controls.Add(CbViewHack);

            CkViewAdmfail = new CheckBox
            {
                Left = 40, Top = 192, Width = 177, Height = 17,
                Text = "View Admission failure message",
            };
            Controls.Add(CkViewAdmfail);
        }

        private Label AddLabel(string text, int x, int y)
        {
            var l = new Label { Text = text, Left = x, Top = y, AutoSize = true };
            Controls.Add(l);
            return l;
        }

        /// <summary>【推断】TSpinEdit 的 MinValue/MaxValue 在 DFM 里都是 0（VCL 视为不限），这里开放到 int 上限。</summary>
        private NumericUpDown AddSpin(int x, int y, int w)
        {
            var n = new NumericUpDown
            {
                Left = x, Top = y, Width = w,
                Minimum = 0,
                Maximum = int.MaxValue,
                Value = 0,
            };
            Controls.Add(n);
            return n;
        }

        /// <summary>Execute 的前半：把全局值灌进控件。</summary>
        public void LoadValues()
        {
            EHum.Value = Globals.UserEngine.HumLimitTime;
            EMon.Value = Globals.MonLimitTime;
            EZen.Value = Globals.ZenLimitTime;
            ESoc.Value = Globals.SocLimitTime;
            EDec.Value = Globals.DecLimitTime;
            ENpc.Value = Globals.NpcLimitTime;

            ESendBlock.Value = Globals.SENDBLOCK;
            ECheckBlock.Value = Globals.SENDCHECKBLOCK;
            EAvailableBlock.Value = Globals.SENDAVAILABLEBLOCK;
            EGateLoad.Value = Globals.GATELOAD;
            CbViewHack.Checked = Globals.BoViewHackCode;
            CkViewAdmfail.Checked = Globals.BoViewAdmissionfail;
        }

        /// <summary>Execute 的后半：限幅并写回全局（原文 _MIN(150) / _MAX(10)）。</summary>
        public void ApplyValues()
        {
            Globals.UserEngine.HumLimitTime = Math.Min(150, (int)EHum.Value);
            Globals.MonLimitTime = Math.Min(150, (int)EMon.Value);
            Globals.ZenLimitTime = Math.Min(150, (int)EZen.Value);
            Globals.SocLimitTime = Math.Min(150, (int)ESoc.Value);
            Globals.DecLimitTime = Math.Min(150, (int)EDec.Value);
            Globals.NpcLimitTime = Math.Min(150, (int)ENpc.Value);

            Globals.SENDBLOCK = Math.Max(10, (int)ESendBlock.Value);
            Globals.SENDCHECKBLOCK = Math.Max(10, (int)ECheckBlock.Value);
            Globals.SENDAVAILABLEBLOCK = Math.Max(10, (int)EAvailableBlock.Value);
            Globals.GATELOAD = (int)EGateLoad.Value;
            Globals.BoViewHackCode = CbViewHack.Checked;
            Globals.BoViewAdmissionfail = CkViewAdmfail.Checked;
        }

        /// <summary>function TFrmServerValue.Execute。</summary>
        public bool Execute()
        {
            LoadValues();
            if (ShowDialog() == DialogResult.OK)
            {
                ApplyValues();
                return true;
            }
            return false;
        }
    }
}
