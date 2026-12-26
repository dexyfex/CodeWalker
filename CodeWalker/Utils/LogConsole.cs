using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CodeWalker.Utils;

public enum LogLevel
{
    Info,
    Warning,
    Error,
    Exception,
}

/// <summary>
/// Collects Trace output, Console output and exceptions for the console window (see <see cref="ConsoleForm"/>).
/// Callers only write an entry to a channel; formatting and storing it happens in a background reader task,
/// so logging from loading code or a first-chance exception storm stays cheap.
/// </summary>
public static class LogConsole
{
    private readonly record struct Entry(long UtcTicks, LogLevel Level, int ThreadId, string Text, object[] Args, Exception Exception, TextWriter Echo);

    private const int MaxPending = 100_000; // past this many unprocessed entries, new ones are dropped (and counted)
    public const int HistorySize = 10_000; // formatted entries kept for the window

    // Wait mode makes TryWrite return false when full (instead of dropping silently), so drops can be counted.
    // Synchronous continuations stay off so the reader never runs inline on a logging caller's thread.
    private static readonly Channel<Entry> pending = Channel.CreateBounded<Entry>(new BoundedChannelOptions(MaxPending)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });
    private static long dropped;

    private static readonly object historyLock = new();
    private static readonly string[] history = new string[HistorySize];
    private static long historyEnd; // sequence number of the next entry to be stored

    private static readonly object installLock = new();
    private static Task? reader;
    private static StreamWriter? logFile;
    [ThreadStatic] private static bool isLoggingThread;

    /// <summary>
    /// The file everything is also written to (by the reader task), or null when it couldn't be created.
    /// </summary>
    public static string LogFilePath { get; private set; }

    /// <summary>
    /// Also log exceptions as they're thrown, including the ones that are caught and handled (or swallowed).
    /// </summary>
    public static bool LogFirstChanceExceptions { get; set; } = true;

    /// <summary>
    /// How many entries were dropped because the reader task fell too far behind.
    /// </summary>
    public static long Dropped => Interlocked.Read(ref dropped);

    /// <summary>
    /// Starts the reader task and hooks up Trace, Console and the exception events. Safe to call more than once.
    /// </summary>
    public static void Install()
    {
        lock (installLock)
        {
            if (reader is not null) return;

            OpenLogFile();
            reader = Task.Run(RunAsync);

            Trace.Listeners.Add(new Listener());
            if (!Debugger.IsAttached)
            {
                // its OutputDebugString costs ~10 µs per message on the calling thread, which is only
                // worth it when a debugger is there to show it
                Trace.Listeners.Remove("Default");
            }
            Console.SetOut(new ConsoleWriter(Console.Out, LogLevel.Info));
            Console.SetError(new ConsoleWriter(Console.Error, LogLevel.Error));

            AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Trace.TraceError("Unhandled exception: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (s, e) => Trace.TraceError("Unobserved task exception: " + e.Exception);
            Application.ThreadException += OnThreadException;
        }
    }

    /// <summary>
    /// Raised on the logging thread for every error that's logged, with its text.
    /// </summary>
    public static event Action<string>? ErrorLogged;

    /// <summary>
    /// Appends every error logged from now on to <paramref name="box"/>, until it's disposed.
    /// </summary>
    public static void AppendErrorsTo(TextBoxBase box)
    {
        void OnError(string text)
        {
            try
            {
                if (box.IsHandleCreated && !box.IsDisposed)
                {
                    box.BeginInvoke(() => box.AppendText(text + Environment.NewLine));
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                //the window closed in the meantime
            }
        }
        ErrorLogged += OnError;
        box.Disposed += (_, _) => ErrorLogged -= OnError;
    }

    public static void Log(LogLevel level, string text)
    {
        Enqueue(level, text, null, null, null);
    }

    /// <summary>
    /// Copies the entries stored since sequence number <paramref name="from"/> (or the oldest still kept)
    /// into <paramref name="lines"/>, and returns the sequence number to continue from.
    /// </summary>
    public static long ReadSince(long from, List<string> lines)
    {
        lock (historyLock)
        {
            for (var i = Math.Max(from, historyEnd - HistorySize); i < historyEnd; i++)
            {
                lines.Add(history[i % HistorySize]);
            }
            return historyEnd;
        }
    }

    private static void Enqueue(LogLevel level, string text, object[] args, Exception exception, TextWriter echo)
    {
        var entry = new Entry(DateTime.UtcNow.Ticks, level, Environment.CurrentManagedThreadId, text, args, exception, echo);
        if (!pending.Writer.TryWrite(entry))
        {
            Interlocked.Increment(ref dropped);
        }
    }

    private static async Task RunAsync()
    {
        var sb = new StringBuilder();
        var batch = new List<string>();
        await foreach (var entry in pending.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            // set per entry, since each one can continue on a different thread-pool thread
            isLoggingThread = true;
            try
            {
                batch.Add(Format(entry, sb));
                entry.Echo?.WriteLine(entry.Text);
                if (entry.Level == LogLevel.Error && entry.Text != null)
                {
                    ErrorLogged?.Invoke(entry.Args is { Length: > 0 } ? string.Format(entry.Text, entry.Args) : entry.Text);
                }
            }
            catch (Exception ex)
            {
                batch.Add("[failed to log an entry: " + ex.Message + "]");
            }
            finally
            {
                isLoggingThread = false;
            }

            // store once the channel is drained, so the file is flushed per burst rather than per line
            if (batch.Count >= 1000 || pending.Reader.Count == 0) Store(batch);
        }
    }

    private static void Store(List<string> batch)
    {
        if (batch.Count == 0) return;
        lock (historyLock)
        {
            foreach (var line in batch)
            {
                history[historyEnd % HistorySize] = line;
                historyEnd++;
            }
        }
        if (logFile != null)
        {
            try
            {
                foreach (var line in batch)
                {
                    logFile.WriteLine(line);
                }
                logFile.Flush(); // once per batch, so a crash loses at most what's still queued
            }
            catch (IOException)
            {
                logFile = null; // e.g. the disk filled up; the console keeps working
            }
        }
        batch.Clear();
    }

    /// <summary>
    /// CodeWalker.log next to the exe, overwritten each run. Another CodeWalker process (say the RPF Explorer
    /// next to the world view) already has that open, so it falls back to one named after the process id.
    /// </summary>
    private static void OpenLogFile()
    {
        foreach (var name in (ReadOnlySpan<string>)["CodeWalker.log", $"CodeWalker.{Environment.ProcessId}.log"])
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            try
            {
                logFile = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read));
                LogFilePath = path;
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Trace.TraceError("Unhandled exception: " + ex);
            }
        }
    }

    private static string Format(in Entry entry, StringBuilder sb)
    {
        sb.Clear();
        sb.Append(new DateTime(entry.UtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss.fff"));
        sb.Append(entry.Level switch
        {
            LogLevel.Warning => " WRN [",
            LogLevel.Error => " ERR [",
            LogLevel.Exception => " EXC [",
            _ => " INF [",
        });
        sb.Append(entry.ThreadId).Append("] ");

        if (entry.Text != null)
        {
            sb.Append(entry.Args is { Length: > 0 } ? string.Format(entry.Text, entry.Args) : entry.Text);
        }
        if (entry.Exception is { } ex)
        {
            sb.Append(ex.GetType().FullName).Append(": ").Append(ex.Message);
            if (ex.TargetSite is { } site)
            {
                sb.Append("  (in ").Append(site.DeclaringType?.FullName).Append('.').Append(site.Name).Append(')');
            }
        }
        return sb.ToString().ReplaceLineEndings("\r\n");
    }

    private static void OnFirstChanceException(object sender, FirstChanceExceptionEventArgs e)
    {
        // the reader's own exceptions would feed back into the channel
        if (!LogFirstChanceExceptions || isLoggingThread) return;
        Enqueue(LogLevel.Exception, null, null, e.Exception, null);
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
    {
        Trace.TraceError("Unhandled exception: " + e.Exception);

        // what WinForms shows when nothing handles this event
        using var dialog = new ThreadExceptionDialog(e.Exception);
        if (dialog.ShowDialog() == DialogResult.Abort)
        {
            Application.Exit();
            Environment.Exit(0);
        }
    }

    private sealed class Listener : TraceListener
    {
        public override bool IsThreadSafe => true;

        public override void Write(string message) => Enqueue(LogLevel.Info, message, null, null, null);
        public override void WriteLine(string message) => Enqueue(LogLevel.Info, message, null, null, null);

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string message)
            => Enqueue(Level(eventType), message, null, null, null);

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string format, params object[] args)
            => Enqueue(Level(eventType), format, args, null, null);

        private static LogLevel Level(TraceEventType eventType) => eventType switch
        {
            TraceEventType.Critical or TraceEventType.Error => LogLevel.Error,
            TraceEventType.Warning => LogLevel.Warning,
            _ => LogLevel.Info,
        };
    }

    /// <summary>
    /// Turns Console writes into one entry per line. The original writer still gets every line,
    /// written from the reader task, so output redirected from the command line keeps working.
    /// Console.SetOut wraps this in a synchronized writer, so it's only used by one thread at a time.
    /// </summary>
    private sealed class ConsoleWriter(TextWriter echo, LogLevel level) : TextWriter
    {
        private readonly StringBuilder line = new();

        public override Encoding Encoding => Encoding.Unicode;

        public override void Write(char value)
        {
            if (value == '\n') EndLine();
            else if (value != '\r') line.Append(value);
        }

        public override void Write(ReadOnlySpan<char> buffer)
        {
            int newline;
            while ((newline = buffer.IndexOf('\n')) >= 0)
            {
                line.Append(buffer[..newline].TrimEnd('\r'));
                EndLine();
                buffer = buffer[(newline + 1)..];
            }
            line.Append(buffer);
        }

        public override void Write(char[] buffer, int index, int count) => Write(buffer.AsSpan(index, count));
        public override void Write(string value) => Write(value.AsSpan());
        public override void WriteLine(string value)
        {
            Write(value.AsSpan());
            EndLine();
        }

        private void EndLine()
        {
            Enqueue(level, line.ToString(), null, null, echo);
            line.Clear();
        }
    }
}