using System.Numerics;
using Ava3D.Demo.Textures;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// Five neon tubes on a night wall, from half as bright as white to sixteen times, and bloom switched off,
/// on, and pushed through its two settings in turn.
///
/// The old version of this scene was three coloured strips with bloom always on, and it showed nothing,
/// because there was nothing to compare the glow with. Bloom's whole job is to show brightness the screen
/// cannot: past white, every lamp is the same pixel. So the tubes are one colour at five brightnesses, the
/// scene starts with bloom off so the watcher sees four of them come out identical, and then it is the glow
/// alone that tells them apart.
/// </summary>
public sealed class BloomScene : DemoScene
{
    private const float Cycle = 24f;

    /// <summary>How bright each tube is, in multiples of white. Labelled under each tube.</summary>
    private static readonly float[] Levels = [0.5f, 1f, 2f, 4f, 16f];

    private static readonly Vector3 Neon = new(0.45f, 0.80f, 1.00f);

    private const float Spacing = 1.45f;
    private const float TubeY = 1.55f;

    private string? _caption;

    public override string Title => "Bloom";

    public override string Summary => "Brightness past white, shown as light spilling past the edge";

    public override string Notes =>
        """
        Five tubes, one colour, at half, one, two, four and sixteen times white. With bloom off, everything
        from one upwards comes out as the same white, because that is as bright as a screen goes. Bloom is
        what puts the difference back: the part of the picture brighter than a threshold is blurred and
        added on top, so a brighter lamp spills further past its own edge.

        Scene.LinearHdr renders into a floating-point target, and bloom is then taken from that linear image
        before the tone curve. HdrBloomThreshold is in the same units as the tubes' EmissiveColor, which is
        why it can be above one: ordinary white stays sharp, and only real light blooms. Watch the
        threshold climb in the third beat. Each tube stops glowing as the threshold passes its own
        brightness, dimmest first.

        BloomIntensity is how much of the blur is added back, and zero turns the effect off and skips its
        work. BloomRadius is how far the glow spreads, in device pixels rather than metres. A lens effect
        belongs to the picture, so a lamp's glow stays the same size as the camera backs away.

        The pole in front of the brightest tube is there on purpose. Bloom is added to the finished image,
        so the glow washes over the pole's silhouette the way glare does in a lens.

        With LinearHdr off, the compatibility pipeline blooms the tone-mapped picture instead, with
        BloomThreshold between 0 and 1. Everything past white arrives as white first there, so the ×4 and
        ×16 tubes would glow the same. The stats panel reports which pipeline the renderer actually used.
        """;

    public override SceneLook Look => SceneLook.Blueprint;

    public override bool Animates => true;

    public override bool FramesItself => true;

    public override bool DrivesCamera => true;

    public override string? Caption => _caption;

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(Cycle);

    public override void Frame(Camera camera)
    {
        camera.Target = new Vector3(0f, 1.15f, 0f);
        camera.Distance = 6.3f;
        camera.Yaw = 0.10f;
        camera.Pitch = 0.08f;
        camera.FieldOfView = 50f;
        camera.NearPlane = 0.2f;
        camera.FarPlane = 60f;
    }

    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(4, 5, 9);
        scene.LinearHdr = true;
        scene.Exposure = 1f;

        scene.HdrBloomThreshold = 1f;
        scene.BloomIntensity = 0f;
        scene.BloomRadius = 20f;

        scene.Lights.Clear();

        // A cold, dim night sky, so the wall is readable where no tube reaches and black where one does not.
        scene.Environment = new EnvironmentLight
        {
            SkyColor = new Vector3(0.020f, 0.026f, 0.045f),
            GroundColor = new Vector3(0.010f, 0.009f, 0.008f)
        };

        // Each tube puts a faint pool on the wall behind it, so the wall agrees there is a lamp there — and
        // only faint, growing with the square root of the tube, because a wall washed bright looks like
        // glow already and the first beat would have nothing to compare the bloom with.
        for (var i = 0; i < Levels.Length; i++)
            scene.Lights.Add(new PointLight
            {
                Position = new Vector3(X(i), TubeY, -0.12f),
                Color = Neon,
                Intensity = 0.07f * MathF.Sqrt(Levels[i]),
                Range = 1.3f,
                Decay = 2f
            });

        // A street lamp somewhere above and to the left, out of shot: enough to show there is a wall and a
        // pavement, and nowhere near bright enough to bloom.
        scene.Lights.Add(new SpotLight
        {
            Position = new Vector3(-5.5f, 5.5f, 3.5f),
            Direction = Vector3.Normalize(new Vector3(0.55f, -0.75f, -0.45f)),
            Color = new Vector3(1.00f, 0.72f, 0.42f),
            Intensity = 5.5f,
            Range = 14f,
            InnerConeDegrees = 18f,
            OuterConeDegrees = 42f
        });

        var concrete = Room.Plaster();
        scene.Children.Add(new MeshNode(Primitives.Box(22f, 6f, 0.3f), Surface(concrete, new Vector3(0.15f, 0.15f, 0.16f), 0.9f))
        {
            Name = "wall",
            Position = new Vector3(0f, 2.8f, -0.55f),
            IsPickable = false
        });

        // Wet tarmac: dark and fairly smooth, so the floor catches a little of the wall's light.
        scene.Children.Add(new MeshNode(Primitives.Box(22f, 0.2f, 9f), Surface(concrete, new Vector3(0.05f, 0.05f, 0.055f), 0.42f))
        {
            Name = "floor",
            Position = new Vector3(0f, -0.1f, 3.8f),
            IsPickable = false
        });
    }

    public override Node BuildSubject()
    {
        var root = new Node { Name = "tubes" };

        var tube = Primitives.Cylinder(0.06f, 0.06f, 1.05f, 20);
        var cap = Primitives.Sphere(0.06f, 16, 10);
        var bracket = Primitives.Box(0.05f, 0.16f, 0.12f);
        var metal = new Material
        {
            BaseColor = new Vector4(0.20f, 0.20f, 0.22f, 1f),
            Metallic = 0.9f,
            Roughness = 0.45f
        };

        for (var i = 0; i < Levels.Length; i++)
        {
            // Lit, black, and emissive: the glass is only its light. Unlit would pass the colour through
            // without it ever being brighter than white, which is the one thing this scene needs it to be.
            var glass = new Material
            {
                BaseColor = new Vector4(0.02f, 0.02f, 0.02f, 1f),
                Roughness = 0.2f,
                EmissiveColor = Neon * Levels[i]
            };

            var fitting = new Node { Name = $"tube ×{Levels[i]}", Position = new Vector3(X(i), TubeY, -0.24f) };
            fitting.Children.Add(new MeshNode(tube, glass) { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f) });
            fitting.Children.Add(new MeshNode(cap, glass) { Position = new Vector3(-0.525f, 0f, 0f) });
            fitting.Children.Add(new MeshNode(cap, glass) { Position = new Vector3(0.525f, 0f, 0f) });
            fitting.Children.Add(new MeshNode(bracket, metal) { Position = new Vector3(-0.38f, 0f, -0.07f) });
            fitting.Children.Add(new MeshNode(bracket, metal) { Position = new Vector3(0.38f, 0f, -0.07f) });
            root.Children.Add(fitting);

            // The number, painted small and dim under each tube: dark enough never to bloom itself.
            root.Children.Add(new LabelNode
            {
                Text = Levels[i] < 1f ? "×0.5" : $"×{Levels[i]:0}",
                Options = new TextOptions { Size = 96f },
                Height = 0.30f,
                Color = new Vector3(0.70f, 0.74f, 0.80f),
                Position = new Vector3(X(i), TubeY - 0.62f, -0.36f)
            });
        }

        // A pole in front of the brightest tube, for the glow to wash over.
        root.Children.Add(new MeshNode(Primitives.Cylinder(0.055f, 0.055f, 3.2f, 16), metal)
        {
            Name = "pole",
            Position = new Vector3(X(4) + 0.32f, 1.6f, 0.55f)
        });

        return root;
    }

    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        var t = (float)(elapsed % Cycle);

        // Off; on; the threshold climbing past every tube and back; the radius swept and back.
        var on = Smooth((t - 5f) / 0.8f);
        var climb = t is > 12f and < 18.5f ? Smooth((t - 12.5f) / 4.5f) * (1f - Smooth((t - 18f) / 0.5f)) : 0f;
        var sweep = t > 18.5f ? MathF.Sin(Math.Clamp((t - 18.5f) / 5.5f, 0f, 1f) * MathF.PI) : 0f;

        scene.BloomIntensity = 0.85f * on;
        scene.HdrBloomThreshold = 1f + climb * 19f;
        scene.BloomRadius = 20f + sweep * 44f;

        _caption = t switch
        {
            < 5f => "Bloom off. Past ×1, every tube is the same white.",
            < 12f => "Bloom on. The brighter the tube, the further its light spills.",
            < 18.5f => "HdrBloomThreshold rising. Each tube stops glowing as the threshold passes it.",
            _ => "BloomRadius. How far the glow reaches, in screen pixels."
        };

        // A slow sway, so the glow can be seen to stay the same size while the tubes move across the frame.
        camera.Yaw = 0.10f + MathF.Sin((float)elapsed * 0.21f) * 0.09f;
    }

    private static float X(int index) => (index - (Levels.Length - 1) / 2f) * Spacing;

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static Material Surface(Room.Surface surface, Vector3 tint, float roughness) => new()
    {
        BaseColorTexture = surface.BaseColor,
        MetallicRoughnessTexture = surface.MetallicRoughness,
        NormalTexture = surface.Normal,
        BaseColor = new Vector4(tint, 1f),
        Roughness = roughness,
        UvSource = UvSource.Triplanar,
        UvSpace = MappingSpace.World,
        UvDensity = 0.8f,
        UvSharpness = 6f
    };
}
