using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.Utils
{
    public static class FormUtils
    {
        public static void InvokeIfRequired(this Control control, Action action)
        {
            if (control.InvokeRequired)
            {
                control.Invoke(action);
                return;
            }

            action();
        }

        public static async Task InvokeIfRequiredAsync(this Control control, Action action, CancellationToken ct = default)
        {
            if (control.InvokeRequired)
            {
                await control.InvokeAsync(action);
                return;
            }

            action();
        }

        public static async Task<T> InvokeIfRequiredAsync<T>(this Control control, Func<T> func, CancellationToken ct = default)
        {
            if (control.InvokeRequired)
            {
                return await control.InvokeAsync(func, ct);
            }

            return func();
        }
        
        public static async Task InvokeIfRequiredAsync(this Control control, Func<CancellationToken, ValueTask> func, CancellationToken ct = default)
        {
            if (control.InvokeRequired)
            {
                await control.InvokeAsync(func, ct);
                return;
            }

            await func(ct);
        }
        
        public static async Task<T> InvokeIfRequiredAsync<T>(this Control control, Func<CancellationToken, ValueTask<T>> func, CancellationToken ct = default)
        {
            if (control.InvokeRequired)
            {
                return await control.InvokeAsync(func, ct);
            }

            return await func(ct);
        }
    }
}
