using System.Numerics;
using Ava3D.Demo.Engine;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A mirror sphere in a small closed room, reflecting the room it stands in — a picture of the room, taken
/// from the mirror's own position and given back to it as an <see cref="EnvironmentProbe"/>.
///
/// The room is six flat colours rather than anything textured, so what the mirror shows is unmistakably
/// this room and not a stock image: catch the reflection changing and there is nowhere else it could have
/// come from.
/// </summary>
public sealed class CapturedReflectionsScene : DemoScene
{
    private static readonly Vector3 RoomHalf = new(2.2f, 1.6f, 2.2f);
    private static readonly Vector3 RoomCenter = new(0f, RoomHalf.Y, 0f);
    private static readonly Vector3 LampPosition = new(0f, RoomHalf.Y * 2f - 0.35f, 0f);

    private static readonly Vector3 WarmLight = new(1.00f, 0.78f, 0.52f);
    private static readonly Vector3 CoolLight = new(0.55f, 0.75f, 1.00f);

    private const float WallThickness = 0.12f;
    private const float SphereRadius = 0.5f;
    private const float SwitchSeconds = 4.0f;

    private readonly CancellationTokenSource _cts = new();

    private PointLight? _lamp;
    private Material? _lampPanel;
    private EnvironmentProbe? _probe;
    private Node? _mirrorSphere;

    private bool _capturing;
    private bool? _appliedWarm;
    private string? _caption = "Lamp: warm — waiting to capture the room…";

    public override string Title => "Captured reflections";

    public override string Summary => "A mirror sphere reflects the room it stands in, captured into its own probe";

    public override string Notes =>
        """
        The mirror sphere has no picture of its own to reflect. A room is rendered once from the sphere's
        own position, with the sphere itself left out of that render, and the result becomes the sphere's
        EnvironmentProbe — EnvironmentProbe.CaptureAsync does the rendering: six 90° faces folded into one
        image, handed to the probe with Replace. Nothing here is a precomputed environment map; every wall
        the mirror shows is the same coloured wall standing behind you.

        The lamp switches between warm and cool light every few seconds, and each switch recaptures the
        room, so the mirror's reflection changes because the picture it is showing was taken again under
        the new light — not because anything about the sphere changed. The matte sphere beside it only ever
        answers to the lamp directly, which is what a surface with nothing to reflect does instead.

        Exclude is what keeps the mirror out of its own capture: a probe photographing its own unfiltered
        reflection would have nothing true left to show.
        """;

    public override SceneLook Look => SceneLook.Studio;

    public override bool Animates => true;

    public override bool FramesItself => true;

    public override string? Caption => _caption;

    public override void Frame(Camera camera)
    {
        // Distance has to stay well inside the room's own half-extent (2.2 m): a closed box has no
        // "outside view" of itself, only the flat exterior of whichever wall the camera ends up behind.
        camera.Target = new Vector3(0f, 0.75f, 0f);
        camera.Distance = 1.7f;
        camera.Yaw = 0.5f;
        camera.Pitch = 0.12f;
        camera.FieldOfView = 55f;
        camera.NearPlane = 0.05f;
        camera.FarPlane = 30f;
    }

    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(4, 4, 6);

        // No sky above and no ground below: a closed room has neither, and the only light in it is the
        // lamp — the same light the mirror's reflection has to answer to.
        scene.Environment = new EnvironmentLight { SkyColor = new Vector3(0.01f), GroundColor = new Vector3(0.006f) };

        scene.Lights.Clear();

        _lamp = new PointLight
        {
            Position = LampPosition,
            Color = WarmLight,
            Intensity = 6f,
            Decay = 2f,
            CastsShadows = false
        };
        scene.Lights.Add(_lamp);

        _lampPanel = new Material
        {
            Name = "lamp panel",
            BaseColor = new Vector4(0.02f, 0.02f, 0.02f, 1f),
            EmissiveColor = WarmLight * 4f,
            Roughness = 0.4f
        };
        scene.Children.Add(new MeshNode(Primitives.Box(0.5f, 0.05f, 0.5f), _lampPanel)
        {
            Name = "lamp",
            Position = LampPosition,
            CastsShadow = false,
            IsPickable = false
        });

        AddWalls(scene);

        _probe = new EnvironmentProbe
        {
            Name = "captured-reflections",
            Position = RoomCenter,
            Bounds = new BoundingBox(RoomCenter - RoomHalf, RoomCenter + RoomHalf)
        };
        scene.Environment.Probes.Add(_probe);
    }

    public override Node BuildSubject()
    {
        var group = new Node { Name = "spheres" };
        var sphere = Primitives.Sphere(SphereRadius, 48, 32);

        var mirror = new MeshNode(sphere, new Material
        {
            Name = "mirror",
            BaseColor = new Vector4(0.92f, 0.90f, 0.86f, 1f),
            Metallic = 1f,
            Roughness = 0.05f
        })
        {
            Name = "mirror sphere",
            Position = new Vector3(-0.65f, SphereRadius, 0.25f)
        };
        _mirrorSphere = mirror;
        group.Children.Add(mirror);

        group.Children.Add(new MeshNode(sphere, new Material
        {
            Name = "matte",
            BaseColor = new Vector4(0.72f, 0.70f, 0.68f, 1f),
            Metallic = 0f,
            Roughness = 0.65f
        })
        {
            Name = "matte sphere",
            Position = new Vector3(0.70f, SphereRadius, -0.30f)
        });

        return group;
    }

    public override void Update(Scene scene, double elapsed)
    {
        var warm = (int)(elapsed / SwitchSeconds) % 2 == 0;

        if (warm != _appliedWarm && !_capturing)
        {
            _appliedWarm = warm;
            ApplyLamp(warm);
            _ = RecaptureAsync(scene);
        }

        _caption = _capturing
            ? $"Lamp: {(warm ? "warm" : "cool")} — capturing the room into the mirror…"
            : $"Lamp: {(warm ? "warm" : "cool")} — mirror shows the captured room";

        scene.Invalidate();
    }

    public override void Retire() => _cts.Cancel();

    private void ApplyLamp(bool warm)
    {
        var color = warm ? WarmLight : CoolLight;
        _lamp!.Color = color;
        _lampPanel!.EmissiveColor = color * 4f;
    }

    /// <summary>
    /// Renders the room from the probe's own position — the mirror sphere excluded, so it never
    /// photographs its own unfiltered self — and gives the result to the probe.
    /// </summary>
    private async Task RecaptureAsync(Scene scene)
    {
        _capturing = true;
        try
        {
            var image = await _probe!.CaptureAsync(OffscreenRenderers.Shared, scene, new ProbeCaptureOptions
            {
                FaceSize = 128,
                Exclude = node => ReferenceEquals(node, _mirrorSphere),
                CacheKey = "captured-reflections"
            }, _cts.Token);

            if (_cts.IsCancellationRequested)
                return;

            _probe.Replace(image);
            scene.Invalidate();

            // Not needed for correctness — the scene above already draws with the new image once its
            // filter lands on its own worker — but waiting for it here is what makes "captured" in the
            // caption true rather than merely started.
            await scene.Environment.PrepareAsync(_cts.Token);
            scene.Invalidate();
        }
        catch (OperationCanceledException)
        {
            // The scene was retired mid-capture; there is nothing left to show the result to.
        }
        finally
        {
            _capturing = false;
        }
    }

    private static void AddWalls(Scene scene)
    {
        var hx = RoomHalf.X;
        var hy = RoomHalf.Y;
        var hz = RoomHalf.Z;
        var t = WallThickness;
        var c = RoomCenter;

        Wall(scene, "floor", new Vector3(0.85f, 0.85f, 0.85f), Primitives.Box(hx * 2f, t, hz * 2f),
            new Vector3(c.X, -t / 2f, c.Z));
        Wall(scene, "ceiling", new Vector3(0.05f, 0.05f, 0.06f), Primitives.Box(hx * 2f, t, hz * 2f),
            new Vector3(c.X, hy * 2f + t / 2f, c.Z));
        Wall(scene, "wall red", new Vector3(0.75f, 0.12f, 0.10f), Primitives.Box(hx * 2f, hy * 2f, t),
            new Vector3(c.X, c.Y, c.Z - hz - t / 2f));
        Wall(scene, "wall green", new Vector3(0.10f, 0.62f, 0.18f), Primitives.Box(hx * 2f, hy * 2f, t),
            new Vector3(c.X, c.Y, c.Z + hz + t / 2f));
        Wall(scene, "wall blue", new Vector3(0.10f, 0.20f, 0.70f), Primitives.Box(t, hy * 2f, hz * 2f),
            new Vector3(c.X - hx - t / 2f, c.Y, c.Z));
        Wall(scene, "wall yellow", new Vector3(0.85f, 0.72f, 0.08f), Primitives.Box(t, hy * 2f, hz * 2f),
            new Vector3(c.X + hx + t / 2f, c.Y, c.Z));
    }

    private static void Wall(Scene scene, string name, Vector3 color, Mesh mesh, Vector3 position) =>
        scene.Children.Add(new MeshNode(mesh, new Material { BaseColor = new Vector4(color, 1f), Roughness = 0.85f })
        {
            Name = name,
            Position = position,
            IsPickable = false
        });
}
