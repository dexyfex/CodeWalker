using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CodeWalker.Utils
{
    /// <summary>
    /// Shows what <see cref="LogConsole"/> collects. Lines are pulled from its history on a UI timer,
    /// so a burst of logging costs one append per tick instead of one per line.
    /// </summary>
    public class ConsoleForm : Form
    {
        private static ConsoleForm instance;

        private const int MaxTextLength = 4_000_000; // past this the box is rebuilt from the kept history

        private readonly TextBox output = new()
        {
            Multiline = true,
            ReadOnly = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 9f),
            MaxLength = 0,
        };
        private readonly ToolStripButton pauseButton = new("Pause") { CheckOnClick = true, ToolTipText = "Stop adding new lines; they're shown when unpaused" };
        private readonly ToolStripButton firstChanceButton = new("First-chance exceptions")
        {
            CheckOnClick = true,
            ToolTipText = "Also log exceptions as they're thrown, including the ones that are caught and handled",
        };
        private readonly ToolStripLabel droppedLabel = new() { Alignment = ToolStripItemAlignment.Right };
        private readonly Timer timer = new() { Interval = 100 };
        private readonly List<string> lines = new();
        private long next;

        /// <summary>
        /// Opens the console window, or brings it to the front when it's already open.
        /// </summary>
        public static void ShowConsole()
        {
            LogConsole.Install();
            if (instance == null || instance.IsDisposed)
            {
                instance = new ConsoleForm();
                instance.Show();
                return;
            }
            if (instance.WindowState == FormWindowState.Minimized)
            {
                instance.WindowState = FormWindowState.Normal;
            }
            instance.Activate();
        }

        private ConsoleForm()
        {
            Text = "Console - CodeWalker by dexyfex";
            Size = new Size(1000, 550);
            StartPosition = FormStartPosition.WindowsDefaultLocation;
            try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }

            firstChanceButton.Checked = LogConsole.LogFirstChanceExceptions;
            firstChanceButton.CheckedChanged += (s, e) => LogConsole.LogFirstChanceExceptions = firstChanceButton.Checked;

            var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
            toolbar.Items.Add(new ToolStripButton("Clear", null, (s, e) => output.Clear()));
            toolbar.Items.Add(new ToolStripButton("Copy", null, (s, e) => CopyText()) { ToolTipText = "Copy the selection, or everything when nothing is selected" });
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(pauseButton);
            toolbar.Items.Add(firstChanceButton);
            toolbar.Items.Add(droppedLabel);

            Controls.Add(output);
            Controls.Add(toolbar);

            timer.Tick += (s, e) => Pull();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Pull(); // now that the box has a handle, appending the history scrolls it to the newest line
            timer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Dispose();
            base.OnFormClosed(e);
        }

        private void Pull()
        {
            var dropped = LogConsole.Dropped;
            droppedLabel.Text = dropped > 0 ? $"{dropped:N0} dropped" : "";
            if (pauseButton.Checked) return;

            lines.Clear();
            next = LogConsole.ReadSince(next, lines);
            if (lines.Count == 0) return;

            if (output.TextLength > MaxTextLength)
            {
                // keep the box from growing forever: start over from the history the log still keeps
                lines.Clear();
                LogConsole.ReadSince(0, lines);
                output.Clear();
            }
            output.AppendText(string.Join("\r\n", lines) + "\r\n");
        }

        private void CopyText()
        {
            var text = output.SelectionLength > 0 ? output.SelectedText : output.Text;
            if (text.Length > 0)
            {
                Clipboard.SetText(text);
            }
        }
    }
}
