using System.Windows.Forms;

namespace RunGate.Controls
{
    /// <summary>
    /// VCL TMemo 的等价物。
    ///
    /// 【事实】Delphi 的 TMemo.Lines 是 TStrings（Add/Count/Clear）；
    /// 而 .NET 的 TextBox.Lines 是 string[]，没有 Add/Count/Clear。
    /// 这里用 Subclass + 适配器把 TStrings 的常用语义补回来，
    /// 使 BCmain2.pas 里的 Memo.Lines.Add(...) / Count / Clear 可以逐行直译。
    /// </summary>
    public class TMemo : TextBox
    {
        private TMemoLines _lines;

        public TMemo()
        {
            Multiline = true;
            WordWrap = true;
            ScrollBars = System.Windows.Forms.ScrollBars.None;
        }

        public new TMemoLines Lines => _lines ?? (_lines = new TMemoLines(this));

        public sealed class TMemoLines
        {
            private readonly TMemo _owner;

            internal TMemoLines(TMemo owner)
            {
                _owner = owner;
            }

            /// <summary>TMemo.Lines.Count（不把结尾换行后的空行算作一行）。</summary>
            public int Count => CountLines(_owner.Text);

            public string this[int index] => ((TextBoxBase)_owner).Lines[index];

            public void Add(string s) => _owner.AppendText(s + "\r\n");

            public void Clear() => _owner.Clear();

            private static int CountLines(string t)
            {
                if (string.IsNullOrEmpty(t)) return 0;
                int n = 1;
                for (int i = 0; i < t.Length; i++)
                {
                    if (t[i] == '\n') n++;
                }
                if (t[t.Length - 1] == '\n') n--;
                return n;
            }
        }
    }
}
