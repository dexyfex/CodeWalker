using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.Utils
{
    /// <summary>
    /// Shows status text on a form at most once per <see cref="Interval"/>. Loading the game file cache reports
    /// thousands of statuses, and invoking the UI thread for each one slows the load down, so only the latest
    /// text is shown. <see cref="Set"/> can be called from any thread.
    /// </summary>
    public sealed class StatusThrottle
    {
        private readonly Control _owner;
        private readonly Action<string> _apply;
        private string? _pending; //latest text not yet shown, null when there's nothing to show
        private int _scheduled; //1 while an update is on its way to the UI thread

        public int Interval { get; init; } = 50;

        public StatusThrottle(Control owner, Action<string> apply)
        {
            _owner = owner;
            _apply = apply;
            owner.HandleCreated += (_, _) => Schedule(); //statuses set before the window was created
        }

        public void Set(string text)
        {
            Volatile.Write(ref _pending, text);
            Schedule();
        }

        private void Schedule()
        {
            if (Volatile.Read(ref _pending) == null)
                return;
            if (Interlocked.Exchange(ref _scheduled, 1) != 0)
                return; //the scheduled update will pick up the latest text
            
            _ = ApplyLater();
        }

        private async Task ApplyLater()
        {
            await Task.Delay(Interval).ConfigureAwait(false);
            try
            {
                if (_owner.IsHandleCreated && !_owner.IsDisposed)
                {
                    _owner.BeginInvoke(Apply);
                    return;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                //the form closed in the meantime
            }
            Volatile.Write(ref _scheduled, 0); //HandleCreated schedules it again once there's a window
        }

        private void Apply()
        {
            Volatile.Write(ref _scheduled, 0); //before taking the text, so a newer one always gets its own update
            var text = Interlocked.Exchange(ref _pending, null);
            if (text is not null && !_owner.IsDisposed)
            {
                _apply(text);
            }
        }
    }
}
