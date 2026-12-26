using System.Diagnostics;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Checks that peds pick up their DLC variation collections (pedname_collection.ymt), and that
/// drawables and textures resolve from the right collection, since every collection reuses the same file names.
/// </summary>
public class PedVariationTests
{
    [Fact, Trait("Category", "GameData")]
    public void Freemode_peds_load_dlc_components()
    {
        GameData.Require();
        var settings = TestSettings.Current;
        using var errors = new TraceErrors();
        var gfc = new GameFileCache(2L * 1024 * 1024 * 1024, 60, settings.GtaPath!, settings.IsEnhanced, "", false, "", _ => { })
        {
            EnableDlc = true,
            LoadPeds = true,
            LoadVehicles = false,
            LoadArchetypes = false,
            LoadAudio = false,
            BuildExtendedJenkIndex = false,
            DoFullStringIndex = false,
        };
        gfc.Init();

        //the drawable files are loaded on the content thread, as in the viewers
        using var stop = new CancellationTokenSource();
        var contentThread = new Thread(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (!gfc.ContentThreadProc()) Thread.Sleep(1);
            }
        }) { IsBackground = true };
        contentThread.Start();

        try
        {
            Assert.Empty(errors.Messages);

            var ped = new Ped();
            ped.Init("mp_f_freemode_01", gfc);
            Assert.True(ped.Collections.Length > 1, "mp_f_freemode_01 has no DLC collections.");
            Assert.True(ped.Collections[0].IsBase);

            const int jbib = 11;
            var baseCount = ped.Collections[0].GetDrawableCount(jbib);
            var total = ped.Collections.Sum(c => c.GetDrawableCount(jbib));
            Assert.True(total > baseCount);

            var missing = new List<string>();
            foreach (var index in new[] { 0, baseCount - 1, baseCount, (baseCount + total) / 2, total - 1 })
            {
                ped.SetComponentDrawable(jbib, index, 0, 0, gfc);
                if ((ped.Drawables[jbib] == null) || (ped.Textures[jbib] == null))
                {
                    missing.Add($"jbib {index} ({ped.DrawableNames[jbib]}): drawable={ped.Drawables[jbib] != null}, texture={ped.Textures[jbib] != null}");
                }
            }
            Assert.True(missing.Count == 0, string.Join("\n", missing));

            //the first DLC drawable has the same file names as the first base one, but must come from its own files
            ped.SetComponentDrawable(jbib, 0, 0, 0, gfc);
            var baseTexture = ped.Textures[jbib];
            ped.SetComponentDrawable(jbib, baseCount, 0, 0, gfc);
            Assert.NotSame(baseTexture, ped.Textures[jbib]);

            //hair-only DLCs store hair first in their ymt, which must still be named hair_xxx and not head_xxx
            const int hair = 2;
            foreach (var coll in ped.Collections)
            {
                foreach (var d in coll.GetComponentData(hair)?.DrawblData3 ?? [])
                {
                    ped.SetComponentDrawable(hair, d, 0, 0, coll, gfc);
                    if ((ped.Drawables[hair] == null) || (ped.Textures[hair] == null))
                    {
                        missing.Add($"hair [{coll}] {ped.DrawableNames[hair]}: drawable={ped.Drawables[hair] != null}, texture={ped.Textures[hair] != null}");
                    }
                }
            }
            Assert.True(missing.Count == 0, string.Join("\n", missing));
            Assert.Contains(ped.Collections, c => (c.GetComponentData(hair)?.DrawblData3?.Length > 0) && (c.GetComponentData(0) == null)); //there is a hair-only DLC to check
        }
        finally
        {
            stop.Cancel();
        }
    }

    /// <summary>
    /// Collects the errors traced while it's listening (the game file cache logs its errors through Trace).
    /// </summary>
    private sealed class TraceErrors : TraceListener
    {
        private readonly List<string> messages = [];

        public TraceErrors() => Trace.Listeners.Add(this);

        public List<string> Messages
        {
            get { lock (messages) return [.. messages]; }
        }

        public override bool IsThreadSafe => true;

        public override void Write(string? message) { }
        public override void WriteLine(string? message) { }

        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
        {
            if (eventType is TraceEventType.Error or TraceEventType.Critical)
            {
                lock (messages) messages.Add(message ?? "");
            }
        }

        protected override void Dispose(bool disposing)
        {
            Trace.Listeners.Remove(this);
            base.Dispose(disposing);
        }
    }
}
