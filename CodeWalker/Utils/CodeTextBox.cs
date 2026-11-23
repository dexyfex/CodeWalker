using ScintillaNET;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CodeWalker.Utils
{
    /// <summary>Scintilla text box with line numbers, system theme colours, and optional XML highlighting and folding.</summary>
    public class CodeTextBox : Scintilla
    {
        private bool xml;
        private string findText;

        public CodeTextBox()
        {
            BorderStyle = ScintillaNET.BorderStyle.None;
            Font = new Font("Courier New", 9.75f);
            ScrollWidth = 1;
            ScrollWidthTracking = true;
            Margins[0].Type = MarginType.Number;
            Margins[1].Width = 0;
            Margins[2].Type = MarginType.Symbol;
            Margins[2].Mask = Marker.MaskFolders;
            Margins[2].Sensitive = true;
            Markers[Marker.Folder].Symbol = MarkerSymbol.BoxPlus;
            Markers[Marker.FolderOpen].Symbol = MarkerSymbol.BoxMinus;
            Markers[Marker.FolderEnd].Symbol = MarkerSymbol.BoxPlusConnected;
            Markers[Marker.FolderMidTail].Symbol = MarkerSymbol.TCorner;
            Markers[Marker.FolderOpenMid].Symbol = MarkerSymbol.BoxMinusConnected;
            Markers[Marker.FolderSub].Symbol = MarkerSymbol.VLine;
            Markers[Marker.FolderTail].Symbol = MarkerSymbol.LCorner;
            AutomaticFold = AutomaticFold.Show | AutomaticFold.Click | AutomaticFold.Change;
            ApplyStyles();
        }

        [DefaultValue(false)]
        public bool Xml
        {
            get => xml;
            set { xml = value; ApplyStyles(); }
        }

        private void ApplyStyles()
        {
            Styles[Style.Default].BackColor = SystemColors.Window;
            Styles[Style.Default].ForeColor = SystemColors.WindowText;
            StyleClearAll();
            Styles[Style.LineNumber].BackColor = SystemColors.Control;
            Styles[Style.LineNumber].ForeColor = SystemColors.GrayText;
            CaretForeColor = SystemColors.WindowText;
            SetFoldMarginColor(true, SystemColors.Control);
            SetFoldMarginHighlightColor(true, SystemColors.Control);

            LexerName = xml ? "xml" : null;
            Margins[2].Width = xml ? 16 : 0;
            if (xml)
            {
                SetProperty("fold", "1");
                SetProperty("fold.html", "1");
                var tag = Color.FromArgb(86, 156, 214);
                var attribute = Color.FromArgb(209, 105, 105);
                var value = Color.FromArgb(206, 145, 64);
                Styles[Style.Xml.Tag].ForeColor = tag;
                Styles[Style.Xml.TagEnd].ForeColor = tag;
                Styles[Style.Xml.XmlStart].ForeColor = tag;
                Styles[Style.Xml.XmlEnd].ForeColor = tag;
                Styles[Style.Xml.Attribute].ForeColor = attribute;
                Styles[Style.Xml.DoubleString].ForeColor = value;
                Styles[Style.Xml.SingleString].ForeColor = value;
                Styles[Style.Xml.Comment].ForeColor = SystemColors.GrayText;
            }
            UpdateLineNumberWidth();
        }

        private void UpdateLineNumberWidth()
        {
            Margins[0].Width = TextWidth(Style.LineNumber, new string('9', Math.Max(Lines.Count.ToString().Length, 2) + 1));
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            //dark scrollbars; WinForms doesn't reliably do this for Scintilla
            if (Application.IsDarkModeEnabled) SetWindowTheme(Handle, "DarkMode_Explorer", null);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            UpdateLineNumberWidth();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            ApplyStyles();
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            //unbound Ctrl+letter shortcuts would otherwise insert control characters
            if (e.KeyChar < 32) e.Handled = true;
            base.OnKeyPress(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                findText = Prompt.ShowDialog(FindForm(), "Find:", "Find", findText ?? SelectedText);
                FindNext();
                return true;
            }
            if (keyData == Keys.F3)
            {
                FindNext();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void FindNext()
        {
            if (string.IsNullOrEmpty(findText)) return;
            TargetStart = SelectionEnd;
            TargetEnd = TextLength;
            if (SearchInTarget(findText) < 0)
            {
                TargetStart = 0;//wrap around
                TargetEnd = TextLength;
                if (SearchInTarget(findText) < 0) return;
            }
            SetSelection(TargetEnd, TargetStart);
            ScrollCaret();
        }
    }
}
