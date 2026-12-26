using System.Numerics;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Runs the real Camera through its view modes. It uses reversed depth (ZFar passed as the near plane),
/// which System.Numerics' own projection functions reject, so each mode is checked end to end for
/// results that make sense.
/// </summary>
public class CameraTests
{
    public enum Mode { Perspective, Orthographic, MapView }

    public static TheoryData<Mode> Modes => new(Enum.GetValues<Mode>());

    private static Camera NewCamera(Mode mode, float yaw = 0.7f, float pitch = -0.4f, int width = 1600, int height = 900)
    {
        // Smoothness 1 and a one-second update move the camera straight to its target.
        var camera = new Camera(1f, 0.005f, 1f)
        {
            IsOrthographic = mode == Mode.Orthographic,
            IsMapView = mode == Mode.MapView,
            TargetRotation = new Vector3(yaw, pitch, 0f),
            TargetDistance = 25f,
        };
        camera.OnWindowResize(width, height);
        camera.SetMousePosition(width / 2, height / 2);
        camera.Update(1f);
        return camera;
    }

    private static void AssertFinite(Matrix4x4 m, string name)
    {
        for (int r = 0; r < 4; r++)
        for (int c = 0; c < 4; c++)
            Assert.True(float.IsFinite(m[r, c]), $"{name}.M{r + 1}{c + 1} is {m[r, c]}");
    }

    private static void AssertFinite(Vector3 v, string name)
        => Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z), $"{name} is {v}");

    private static void AssertClose(Vector3 expected, Vector3 actual, string name, float tolerance = 1e-4f)
        => Assert.True((expected - actual).Length() <= tolerance * Math.Max(1f, expected.Length()), $"{name}: expected {expected}, got {actual}");

    [Theory]
    [MemberData(nameof(Modes))]
    public void Update_gives_finite_matrices(Mode mode)
    {
        foreach (var pitch in new[] { -1.6f, -0.4f, 0f, 0.9f, 1.6f }) // Past the ±1.55 clamp, to check it holds.
        foreach (var (width, height) in new[] { (1600, 900), (300, 1200), (1, 1) })
        {
            var camera = NewCamera(mode, 2.1f, pitch, width, height);
            AssertFinite(camera.ProjMatrix, nameof(camera.ProjMatrix));
            AssertFinite(camera.ViewMatrix, nameof(camera.ViewMatrix));
            AssertFinite(camera.ViewProjMatrix, nameof(camera.ViewProjMatrix));
            AssertFinite(camera.ViewProjInvMatrix, nameof(camera.ViewProjInvMatrix));
            AssertFinite(camera.MouseRay.Position, "MouseRay.Position");
            AssertFinite(camera.MouseRay.Direction, "MouseRay.Direction");
            Assert.All(camera.ViewFrustum.Planes, p => AssertFinite(p.Normal, "frustum plane"));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Mouse_ray_at_the_screen_centre_points_along_the_view(Mode mode)
    {
        var camera = NewCamera(mode);
        AssertClose(camera.ViewDirection, camera.MouseRay.Direction, "MouseRay.Direction", 1e-3f);
    }

    [Fact]
    public void Frustum_keeps_what_is_in_front_and_drops_what_is_behind()
    {
        var camera = NewCamera(Mode.Perspective);
        // The view matrix has no translation, so the frustum planes are relative to the camera.
        var ahead = camera.ViewDirection * 50f;
        var behind = -camera.ViewDirection * 50f;
        var aside = Vector3.Cross(camera.ViewDirection, camera.UpDirection) * 1000f + camera.ViewDirection * 10f;
        Assert.True(camera.ViewFrustum.ContainsSphereNoClipNoOpt(ref ahead, 1f));
        Assert.False(camera.ViewFrustum.ContainsSphereNoClipNoOpt(ref behind, 1f));
        Assert.False(camera.ViewFrustum.ContainsSphereNoClipNoOpt(ref aside, 1f));
    }

    [Fact]
    public void Window_resize_updates_the_projection()
    {
        var camera = NewCamera(Mode.Perspective, width: 1600, height: 900);
        var wide = camera.ProjMatrix.M11;
        camera.OnWindowResize(900, 1600);
        camera.Update(1f);
        Assert.Equal(900f / 1600f, camera.AspectRatio);
        Assert.True(camera.ProjMatrix.M11 > wide, "a narrower window should zoom the horizontal axis in");
        Assert.Equal(camera.ProjMatrix.M22 / camera.AspectRatio, camera.ProjMatrix.M11, 5);
    }

    [Fact]
    public void Map_view_looks_straight_down()
    {
        var camera = NewCamera(Mode.MapView);
        Assert.Equal(-Vector3.UnitZ, camera.ViewDirection);
        Assert.Equal(1000f, camera.Position.Z);
        Assert.Equal(camera.MouseRayNear, camera.MouseRay.Position);
    }
}
