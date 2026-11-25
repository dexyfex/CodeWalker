using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace CodeWalker.Rendering.Utils
{
    /// <summary>
    /// Times the phases of each frame on the render thread and logs a breakdown of frames that take much longer than
    /// usual, with what the GC did during them. Call <see cref="Mark"/> after each phase; the time since the previous
    /// mark goes to that phase. Only use it from the render thread.
    /// </summary>
    public sealed class FrameProfiler
    {
        /// <summary>Frames slower than this, and than <see cref="SlowFrameFactor"/> times the average, are logged.</summary>
        public double SlowFrameMs = 50.0;
        public double SlowFrameFactor = 3.0;
        /// <summary>Phases shorter than this are left out of the log line.</summary>
        public double MinPhaseMs = 1.0;
        /// <summary>At most one slow frame is logged per this many seconds; the rest are counted.</summary>
        public double MinLogIntervalSeconds = 1.0;

        public double AverageFrameMs { get; private set; } = 16.7;
        public double LastFrameMs { get; private set; }

        private const int MaxMarks = 64;
        private readonly string[] names = new string[MaxMarks];
        private readonly long[] ticks = new long[MaxMarks];
        private int count;
        private bool inFrame;
        private long frameStart;
        private long lastMark;

        private int gen0, gen1, gen2;
        private TimeSpan gcPause;
        private long allocated;
        private long threadAllocated;
        private int threadId;

        private long lastLog;
        private int suppressed;

        private readonly List<(string Name, Func<long> Read, bool Bytes)> counters = [];
        private long[] counterStart = [];

        /// <summary>Adds a running total (e.g. items uploaded) whose change during a slow frame is logged with it.</summary>
        public void AddCounter(string name, Func<long> read, bool bytes = false)
        {
            counters.Add((name, read, bytes));
            counterStart = new long[counters.Count];
        }

        /// <summary>Starts timing a frame. Does nothing when a frame is already being timed, so a frame that was
        /// abandoned (e.g. a lock timed out) keeps counting until one is finally shown.</summary>
        public void BeginFrame()
        {
            if (inFrame) return;
            inFrame = true;
            count = 0;
            frameStart = lastMark = Stopwatch.GetTimestamp();
            gen0 = GC.CollectionCount(0);
            gen1 = GC.CollectionCount(1);
            gen2 = GC.CollectionCount(2);
            gcPause = GC.GetTotalPauseDuration();
            allocated = GC.GetTotalAllocatedBytes();
            threadAllocated = GC.GetAllocatedBytesForCurrentThread();
            threadId = Environment.CurrentManagedThreadId;
            for (int i = 0; i < counters.Count; i++) counterStart[i] = counters[i].Read();
        }

        /// <summary>Ends the phase that started at the previous mark.</summary>
        public void Mark(string phase)
        {
            if (!inFrame) return;
            var now = Stopwatch.GetTimestamp();
            if (count < MaxMarks)
            {
                names[count] = phase;
                ticks[count] = now - lastMark;
                count++;
            }
            lastMark = now;
        }

        public void EndFrame()
        {
            if (!inFrame) return;
            inFrame = false;
            var now = Stopwatch.GetTimestamp();
            var ms = Stopwatch.GetElapsedTime(frameStart, now).TotalMilliseconds;
            LastFrameMs = ms;

            if ((ms > SlowFrameMs) && (ms > AverageFrameMs * SlowFrameFactor))
            {
                if (Stopwatch.GetElapsedTime(lastLog, now).TotalSeconds < MinLogIntervalSeconds)
                {
                    suppressed++;
                }
                else
                {
                    Log(ms, now);
                    lastLog = now;
                    suppressed = 0;
                }
            }
            else
            {
                AverageFrameMs += (ms - AverageFrameMs) * 0.05; //slow frames are left out so they don't hide the next one
            }
        }

        private void Log(double ms, long now)
        {
            var sb = new StringBuilder();
            sb.Append($"Slow frame: {ms:F1} ms (average {AverageFrameMs:F1} ms).");
            for (int i = 0; i < count; i++)
            {
                var pms = Stopwatch.GetElapsedTime(0, ticks[i]).TotalMilliseconds;
                if (pms >= MinPhaseMs) sb.Append($" {names[i]} {pms:F1},");
            }
            var rest = Stopwatch.GetElapsedTime(lastMark, now).TotalMilliseconds;
            if (rest >= MinPhaseMs) sb.Append($" unmarked {rest:F1},");
            sb.Length--;

            var pause = (GC.GetTotalPauseDuration() - gcPause).TotalMilliseconds;
            int g0 = GC.CollectionCount(0) - gen0, g1 = GC.CollectionCount(1) - gen1, g2 = GC.CollectionCount(2) - gen2;
            if ((g0 | g1 | g2) != 0 || pause >= MinPhaseMs)
            {
                sb.Append($". GC: {g0} gen0, {g1} gen1, {g2} gen2, paused {pause:F1} ms");
            }
            sb.Append($". Allocated {(GC.GetTotalAllocatedBytes() - allocated) / 1048576.0:F1} MB on all threads");
            if (Environment.CurrentManagedThreadId == threadId) //the render loop can resume on another thread after waiting
            {
                sb.Append($", {(GC.GetAllocatedBytesForCurrentThread() - threadAllocated) / 1048576.0:F1} MB on the render thread");
            }
            for (int i = 0; i < counters.Count; i++)
            {
                var (name, read, bytes) = counters[i];
                var delta = read() - counterStart[i];
                if (delta != 0) sb.Append(bytes ? $". {name} {delta / 1048576.0:F1} MB" : $". {name} {delta}");
            }
            if (suppressed > 0) sb.Append($". {suppressed} slow frames not logged since the last one");
            sb.Append('.');
            Trace.TraceWarning(sb.ToString());
        }
    }
}
