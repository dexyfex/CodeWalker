using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using CodeWalker.GameFiles;
using CodeWalker.Rendering;

namespace CodeWalker.Tests;

/// <summary>
/// Renders frames with the real Renderer and shaders into an offscreen target and checks the pixels.
/// Uses the GPU when there is one, or WARP (the Windows software rasterizer); set CODEWALKER_D3D_WARP=1 to
/// always use WARP, e.g. on a CI agent. No game files are needed: the frames only draw debug geometry.
/// Each frame is also saved as a PNG next to the test binary, to look at when a test fails.
/// </summary>
public class RenderTests
{
    private const int Width = 320;
    private const int Height = 180;

    private static bool UseWarp => Environment.GetEnvironmentVariable("CODEWALKER_D3D_WARP") == "1";

    private sealed class Frame(byte[] pixels, int width, int height)
    {
        private readonly byte[] pixels = pixels;
        public int Width => width;
        public int Height => height;
        public Color this[int x, int y]
        {
            get
            {
                var i = ((y * width) + x) * 4;
                return Color.FromArgb(pixels[i + 3], pixels[i], pixels[i + 1], pixels[i + 2]);
            }
        }
        public Color Background => this[1, 1];

        /// <summary>The centre of the pixels that differ from the background, or null when nothing was drawn.</summary>
        public Vector2? DrawnCentroid()
        {
            var background = Background;
            double sx = 0, sy = 0;
            int n = 0;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (this[x, y] == background) continue;
                sx += x; sy += y; n++;
            }
            return n == 0 ? null : new Vector2((float)(sx / n), (float)(sy / n));
        }

        public static Frame Load(string path)
        {
            using var bitmap = new Bitmap(path);
            var (width, height) = (bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var bgra = new byte[width * height * 4];
            Marshal.Copy(data.Scan0, bgra, 0, bgra.Length);
            bitmap.UnlockBits(data);
            var rgba = new byte[bgra.Length];
            for (int i = 0; i < bgra.Length; i += 4)
            {
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (bgra[i + 2], bgra[i + 1], bgra[i], bgra[i + 3]);
            }
            return new Frame(rgba, width, height);
        }

        /// <summary>How many pixels differ by more than <paramref name="tolerance"/> in any channel.</summary>
        public int CountDifferences(Frame other, int tolerance)
        {
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (Math.Abs(pixels[i] - other.pixels[i]) > tolerance) { count++; i |= 3; }
            }
            return count;
        }

        public void Save(string name)
        {
            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var bgra = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                (bgra[i], bgra[i + 1], bgra[i + 2], bgra[i + 3]) = (pixels[i + 2], pixels[i + 1], pixels[i], pixels[i + 3]);
            }
            Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
            bitmap.UnlockBits(data);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"render-{name}.png"), ImageFormat.Png);
        }
    }

    /// <summary>Renders one frame, calling <paramref name="draw"/> between BeginRender and the selection pass.</summary>
    private static Frame Render(string name, Action<Renderer>? draw = null, bool warp = false)
    {
        // An uninitialised cache: nothing is loaded from game files.
        var cache = new GameFileCache(0, 0, "", false, "", false, "", _ => { }, _ => { });
        var renderer = new Renderer(null, cache);
        renderer.InitHeadless(Width, Height, warp || UseWarp);
        try
        {
            var dx = renderer.DXMan;
            renderer.Update(1f, Width / 2, Height / 2);
            dx.BeginHeadlessFrame();
            renderer.BeginRender(dx.context);
            draw?.Invoke(renderer);
            renderer.RenderSelectionGeometry(MapSelectionMode.Entity);
            renderer.RenderFinalPass();
            renderer.EndRender();
            var frame = new Frame(dx.ReadBackbuffer(out var w, out var h), w, h);
            frame.Save(name);
            return frame;
        }
        finally
        {
            renderer.DeviceDestroyed();
            renderer.DXMan.ShutdownHeadless();
        }
    }

    /// <summary>A white box at <paramref name="offset"/> from the point the camera looks at.</summary>
    private static void WhiteBox(Renderer renderer, Vector3 offset, float size = 0.15f)
    {
        var camera = renderer.camera;
        var target = camera.Position + camera.ViewDirection; // The default camera is 1 unit from its target.
        renderer.WhiteBoxes.Add(new MapBox
        {
            CamRelPos = target - camera.Position + offset,
            BBMin = new Vector3(-size),
            BBMax = new Vector3(size),
            Orientation = Quaternion.Identity,
            Scale = Vector3.One,
        });
    }

    private static (Vector3 Right, Vector3 Up) ScreenAxes(Renderer renderer)
    {
        var camera = renderer.camera;
        var right = Vector3.Normalize(Vector3.Cross(camera.ViewDirection, camera.UpDirection));
        return (right, Vector3.Normalize(Vector3.Cross(right, camera.ViewDirection)));
    }

    [Fact]
    public void Cleared_target_reads_back_as_the_clear_colour()
    {
        var renderer = new Renderer(null, new GameFileCache(0, 0, "", false, "", false, "", _ => { }, _ => { }));
        renderer.InitHeadless(Width, Height, UseWarp);
        try
        {
            var dx = renderer.DXMan;
            dx.BeginHeadlessFrame();
            dx.ClearRenderTarget(dx.context);
            var frame = new Frame(dx.ReadBackbuffer(out var w, out var h), w, h);
            var c = dx.clearcolour;
            Assert.Equal(Color.FromArgb(c.A, c.R, c.G, c.B), frame[Width / 2, Height / 2]);
            Assert.Null(frame.DrawnCentroid());
        }
        finally
        {
            renderer.DeviceDestroyed();
            dx_Shutdown(renderer);
        }
    }

    private static void dx_Shutdown(Renderer renderer) => renderer.DXMan.ShutdownHeadless();

    [Fact]
    public void Empty_frame_is_a_single_colour()
    {
        var frame = Render("empty");
        Assert.Equal((Width, Height), (frame.Width, frame.Height));
        Assert.Null(frame.DrawnCentroid());
    }

    [Fact]
    public void Box_at_the_camera_target_is_drawn_at_the_centre()
    {
        var frame = Render("box-centre", r => WhiteBox(r, Vector3.Zero));
        var centroid = frame.DrawnCentroid();
        Assert.NotNull(centroid);
        Assert.InRange(centroid.Value.X, Width / 2 - 3, Width / 2 + 3);
        Assert.InRange(centroid.Value.Y, Height / 2 - 3, Height / 2 + 3);
        // Boxes are drawn as wireframe, so the middle stays background but the edges around it don't.
        Assert.Equal(frame.Background, frame[Width / 2, Height / 2]);
    }

    [Fact]
    public void Box_moved_right_and_up_is_drawn_right_and_up()
    {
        // Catches mirrored or transposed view and projection matrices in the constant buffers.
        Vector3 right = default, up = default;
        var frame = Render("box-right-up", r =>
        {
            (right, up) = ScreenAxes(r);
            WhiteBox(r, (right * 0.3f) + (up * 0.15f), 0.05f);
        });
        var centroid = frame.DrawnCentroid();
        Assert.NotNull(centroid);
        Assert.True(centroid.Value.X > Width * 0.6f, $"box should be right of centre, was at x={centroid.Value.X}");
        Assert.True(centroid.Value.Y < Height * 0.4f, $"box should be above centre, was at y={centroid.Value.Y}");
    }

    [Fact]
    public void Sphere_at_the_camera_target_is_drawn_at_the_centre()
    {
        var frame = Render("sphere-centre", r =>
        {
            var camera = r.camera;
            r.WhiteSpheres.Add(new MapSphere { CamRelPos = camera.ViewDirection, Radius = 0.15f });
        });
        var centroid = frame.DrawnCentroid();
        Assert.NotNull(centroid);
        Assert.InRange(centroid.Value.X, Width / 2 - 3, Width / 2 + 3);
        Assert.InRange(centroid.Value.Y, Height / 2 - 3, Height / 2 + 3);
    }

    [Fact]
    public void Selection_line_across_the_view_is_drawn_through_the_centre()
    {
        var frame = Render("line", r =>
        {
            var camera = r.camera;
            var (right, _) = ScreenAxes(r);
            var target = camera.Position + camera.ViewDirection;
            r.RenderSelectionLine(target - (right * 0.2f), target + (right * 0.2f), 0xFFFFFFFF);
        });
        var centroid = frame.DrawnCentroid();
        Assert.NotNull(centroid);
        Assert.InRange(centroid.Value.Y, Height / 2 - 3, Height / 2 + 3);
    }

    /// <summary>
    /// A mix of boxes, spheres and lines, rendered with WARP so the result doesn't depend on the GPU, and compared
    /// with References/scene.png from a known-good build. Set CODEWALKER_UPDATE_RENDER_REFERENCES=1 to re-record it
    /// after an intended change to how things are drawn.
    /// </summary>
    [Fact]
    public void Scene_matches_the_reference_image()
    {
        var frame = Render("scene", r =>
        {
            var camera = r.camera;
            var (right, up) = ScreenAxes(r);
            var target = camera.Position + camera.ViewDirection;
            WhiteBox(r, Vector3.Zero, 0.1f);
            WhiteBox(r, (right * 0.35f) - (up * 0.1f), 0.06f);
            r.SelectionBoxes.Add(new MapBox
            {
                CamRelPos = camera.ViewDirection * 1.5f - (right * 0.5f),
                BBMin = new Vector3(-0.1f, -0.2f, -0.05f),
                BBMax = new Vector3(0.1f, 0.2f, 0.05f),
                Orientation = Quaternion.CreateFromYawPitchRoll(0.6f, 0.3f, 0.2f),
                Scale = new Vector3(1f, 1.5f, 1f),
            });
            r.WhiteSpheres.Add(new MapSphere { CamRelPos = camera.ViewDirection + (up * 0.25f), Radius = 0.08f });
            r.RenderSelectionLine(target - (right * 0.6f) - (up * 0.3f), target + (right * 0.6f) - (up * 0.3f), 0xFF00FFFF);
            r.RenderSelectionLine(target - (up * 0.4f), target + (up * 0.4f), 0xFFFF00FF);
        }, warp: true);

        var source = Path.Combine(SourceDirectory(), "References", "scene.png");
        if (Environment.GetEnvironmentVariable("CODEWALKER_UPDATE_RENDER_REFERENCES") == "1" || !File.Exists(source))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "render-scene.png"), source, true);
            Assert.Fail($"Recorded a new reference image at {source}; check it and run again.");
        }
        var reference = Frame.Load(source);
        Assert.Equal((reference.Width, reference.Height), (frame.Width, frame.Height));
        var differences = frame.CountDifferences(reference, tolerance: 2);
        Assert.True(differences == 0, $"{differences} pixels differ from {source}; this frame is render-scene.png next to the test binary.");
    }

    private static string SourceDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
