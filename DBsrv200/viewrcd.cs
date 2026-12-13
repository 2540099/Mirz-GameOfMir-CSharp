using System;
using System.Drawing;
using System.Windows.Forms;
using DBServer.Common;

namespace DBServer
{
    /// <summary>
    /// viewrcd.pas — TFrmFDBViewer 记录查看器
    /// </summary>
    public class FrmFDBViewer : Form
    {
        private DataGridView humanGrid, bagItemGrid, useMagicGrid, saveItemGrid;
        private Button btnApply, btnReadOnly, resetPosition;
        private TabControl tabControl;

        public int RecordIndex;
        public string UserName = "";
        public FDBRecord VRcd;

        public FrmFDBViewer()
        {
            // --- TForm: 833 x 258 ---
            Text = "FrmFDBViewer";
            Width = 833;
            Height = 258;
            BackColor = SystemColors.Control;

            // --- TabbedNotebook1: alClient, 4 TTabPage ---
            tabControl = new TabControl { Dock = DockStyle.Fill };
            TabPage tabHuman = new TabPage("Human");
            TabPage tabBag = new TabPage("BagItem");
            TabPage tabSave = new TabPage("SaveItem");
            TabPage tabUseMagic = new TabPage("UseMagic");

            DataGridView MakeGrid(int colCount, int rowCount, int[] widths)
            {
                var g = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    AllowUserToAddRows = false,
                    RowHeadersVisible = false,
                    ColumnCount = colCount,
                    RowCount = rowCount
                };
                for (int i = 0; i < colCount; i++)
                {
                    g.Columns.Add("col" + i, "");
                    if (widths != null && i < widths.Length)
                        g.Columns[i].Width = widths[i];
                }
                return g;
            }

            humanGrid = MakeGrid(12, 15, null);
            bagItemGrid = MakeGrid(4, 63, new int[] { 48, 88, 63, 125 });
            saveItemGrid = MakeGrid(3, 52, new int[] { 102, 57, 126 });
            useMagicGrid = MakeGrid(4, 27, new int[] { 117, 67, 116, 112 });

            tabHuman.Controls.Add(humanGrid);
            tabBag.Controls.Add(bagItemGrid);
            tabSave.Controls.Add(saveItemGrid);
            tabUseMagic.Controls.Add(useMagicGrid);
            tabControl.TabPages.AddRange(new TabPage[] { tabHuman, tabBag, tabSave, tabUseMagic });

            // Dock=Fill 先加, Dock=Left 后加
            Controls.Add(tabControl);

            // --- Panel1: alLeft, Width=54, BevelOuter=bvNone, Caption=' ' ---
            Panel panel1 = new Panel { Dock = DockStyle.Left, Width = 54, Height = 231, BorderStyle = BorderStyle.None, Text = " " };
            Label label1 = new Label { Text = "Label1", Left = 8, Top = 16, Width = 32, Height = 13 };
            btnReadOnly = new Button { Text = "ReadOnly", Left = 0, Top = 144, Width = 52, Height = 24 };
            btnApply = new Button { Text = "Apply", Left = 0, Top = 176, Width = 52, Height = 24 };
            resetPosition = new Button { Text = "Pos-Reset", Left = 1, Top = 114, Width = 52, Height = 24 };
            panel1.Controls.Add(label1);
            panel1.Controls.Add(btnReadOnly);
            panel1.Controls.Add(btnApply);
            panel1.Controls.Add(resetPosition);
            Controls.Add(panel1);

            btnReadOnly.Click += (s, e) =>
            {
                if (btnReadOnly.BackColor == Color.Olive)
                {
                    btnReadOnly.BackColor = SystemColors.Control;
                    humanGrid.ReadOnly = true;
                    bagItemGrid.ReadOnly = true;
                }
                else
                {
                    if (PasswordDlg.Execute())
                    {
                        btnReadOnly.BackColor = Color.Olive;
                        humanGrid.ReadOnly = false;
                        bagItemGrid.ReadOnly = false;
                    }
                }
            };

            resetPosition.Click += (s, e) =>
            {
                VRcd.Block.DBHuman.Abil.HP = 0;
                VRcd.Block.DBHuman.HomeMap = new ShortString16();
            };
        }

        public new void Refresh()
        {
            RefreshHumanGrid();
            RefreshBagItemGrid();
            RefreshUseMagicGrid();
            RefreshSaveItemGrid();
        }

        private void RefreshHumanGrid()
        {
            var h = VRcd.Block.DBHuman;
            humanGrid.Rows.Clear();
            humanGrid.Columns.Clear();
            humanGrid.Columns.Add("col0", "Field");
            humanGrid.Columns.Add("col1", "Value");
            humanGrid.Rows.Add("Index", RecordIndex.ToString());
            humanGrid.Rows.Add("Name", UserName);
            humanGrid.Rows.Add("Map", h.MapName.Value);
            humanGrid.Rows.Add("CX", h.CX.ToString());
            humanGrid.Rows.Add("CY", h.CY.ToString());
            humanGrid.Rows.Add("Dir", h.Dir.ToString());
            humanGrid.Rows.Add("Job", h.Job.ToString());
            humanGrid.Rows.Add("Sex", h.Sex.ToString());
            humanGrid.Rows.Add("Gold", h.Gold.ToString());
            humanGrid.Rows.Add("Level", h.Abil.Level.ToString());
            humanGrid.Rows.Add("HP", $"{h.Abil.HP}/{h.Abil.MaxHP}");
            humanGrid.Rows.Add("MP", $"{h.Abil.MP}/{h.Abil.MaxMP}");
            humanGrid.Rows.Add("Exp", h.Abil.Exp.ToString());
            humanGrid.Rows.Add("PKPoint", h.PKPoint.ToString());
            humanGrid.Rows.Add("UserId", h.UserId);
        }

        private void RefreshBagItemGrid()
        {
            var b = VRcd.Block.DBBagItem;
            bagItemGrid.Rows.Clear();
            bagItemGrid.Columns.Clear();
            bagItemGrid.Columns.Add("col0", "Slot");
            bagItemGrid.Columns.Add("col1", "Index");
            bagItemGrid.Columns.Add("col2", "MakeIdx");
            bagItemGrid.Columns.Add("col3", "Dura");
            bagItemGrid.Rows.Add("Dress", b.uDress.Index.ToString(), b.uDress.MakeIndex.ToString(), $"{b.uDress.Dura}/{b.uDress.DuraMax}");
            bagItemGrid.Rows.Add("Weapon", b.uWeapon.Index.ToString(), b.uWeapon.MakeIndex.ToString(), $"{b.uWeapon.Dura}/{b.uWeapon.DuraMax}");
            bagItemGrid.Rows.Add("Helmet", b.uHelmet.Index.ToString(), b.uHelmet.MakeIndex.ToString(), $"{b.uHelmet.Dura}/{b.uHelmet.DuraMax}");
            for (int i = 0; i < Grobal2.MAXBAGITEM; i++)
            {
                if (b.Bags[i].Index == 0) break;
                bagItemGrid.Rows.Add($"Bag{i+1}", b.Bags[i].Index.ToString(), b.Bags[i].MakeIndex.ToString(), $"{b.Bags[i].Dura}/{b.Bags[i].DuraMax}");
            }
        }

        private void RefreshUseMagicGrid()
        {
            var m = VRcd.Block.DBUseMagic;
            useMagicGrid.Rows.Clear();
            useMagicGrid.Columns.Clear();
            useMagicGrid.Columns.Add("col0", "MagicId");
            useMagicGrid.Columns.Add("col1", "Key");
            useMagicGrid.Columns.Add("col2", "CurTrain");
            for (int i = 0; i < Grobal2.MAXUSERMAGIC; i++)
            {
                if (m.Magics[i].MagicId <= 0) break;
                useMagicGrid.Rows.Add(m.Magics[i].MagicId.ToString(), m.Magics[i].Key.ToString(), m.Magics[i].CurTrain.ToString());
            }
        }

        private void RefreshSaveItemGrid()
        {
            var s = VRcd.Block.DBSaveItem;
            saveItemGrid.Rows.Clear();
            saveItemGrid.Columns.Clear();
            saveItemGrid.Columns.Add("col0", "MakeIdx");
            saveItemGrid.Columns.Add("col1", "Index");
            saveItemGrid.Columns.Add("col2", "Dura");
            for (int i = 0; i < Grobal2.MAXSAVEITEM; i++)
            {
                if (s.Items[i].MakeIndex > 0)
                {
                    saveItemGrid.Rows.Add(s.Items[i].MakeIndex.ToString(), s.Items[i].Index.ToString(), $"{s.Items[i].Dura}/{s.Items[i].DuraMax}");
                }
            }
        }
    }
}
