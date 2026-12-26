using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

namespace CodeWalker
{
    public static class UiThread
    {
        /// <summary>
        /// Awaitable equivalent of Invoke/BeginInvoke: code after <c>await control.SwitchToUiThread();</c>
        /// runs on the thread that owns the control. Completes synchronously if already on that thread.
        /// Throws ObjectDisposedException/InvalidOperationException if the control can't be marshalled to.
        /// </summary>
        public static UiThreadAwaitable SwitchToUiThread(this Control control)
        {
            ArgumentNullException.ThrowIfNull(control);
            return new UiThreadAwaitable(control);
        }

        /// <summary>
        /// Code after <c>await UiThread.SwitchToThreadPool();</c> runs on a thread pool thread.
        /// Completes synchronously if already on one.
        /// </summary>
        public static ThreadPoolAwaitable SwitchToThreadPool() => default;
    }

    //Stateless on purpose: both compiler async and runtime-async copy the awaiter before resuming,
    //so anything UnsafeOnCompleted stored on it would be lost by the time GetResult runs.
    public readonly struct UiThreadAwaitable : ICriticalNotifyCompletion
    {
        private readonly Control control;

        internal UiThreadAwaitable(Control control)
        {
            this.control = control;
        }

        public UiThreadAwaitable GetAwaiter() => this;

        //InvokeRequired also checks the parent chain, so a child without a handle still marshals through its form.
        public bool IsCompleted => !control.InvokeRequired;

        public void GetResult()
        {
            //InvokeRequired is false both on the UI thread and when nothing in the parent chain has a handle,
            //in which case there was nothing to marshal through and we may be on the wrong thread.
            if (!control.IsHandleCreated && !control.InvokeRequired && SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
            {
                if (control.IsDisposed)
                {
                    throw new ObjectDisposedException(control.GetType().Name);
                }
                throw new InvalidOperationException($"Cannot switch to the UI thread of {control.GetType().Name} before its handle has been created.");
            }
        }

        //BeginInvoke flows the ExecutionContext itself, so both paths are the same.
        public void OnCompleted(Action continuation) => UnsafeOnCompleted(continuation);

        public void UnsafeOnCompleted(Action continuation)
        {
            try
            {
                control.BeginInvoke(continuation);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                //handle destroyed between IsCompleted and here. Resume on the pool, where GetResult sees the missing
                //handle and throws, instead of letting the exception escape the async method (which crashes the process).
                ThreadPool.UnsafeQueueUserWorkItem(static c => c(), continuation, preferLocal: false);
            }
        }
    }

    public readonly struct ThreadPoolAwaitable : ICriticalNotifyCompletion
    {
        public ThreadPoolAwaitable GetAwaiter() => this;

        public bool IsCompleted => Thread.CurrentThread.IsThreadPoolThread && SynchronizationContext.Current == null;

        public void GetResult() { }

        public void OnCompleted(Action continuation) => ThreadPool.QueueUserWorkItem(static c => c(), continuation, preferLocal: false);

        public void UnsafeOnCompleted(Action continuation) => ThreadPool.UnsafeQueueUserWorkItem(static c => c(), continuation, preferLocal: false);
    }
}
