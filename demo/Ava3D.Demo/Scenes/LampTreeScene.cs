using System.Numerics;
using Avalonia.Media;
using Avalonia.Platform;
using Ava3D.Demo.Textures;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A fir in the corner of a dark room, sixteen coloured lamps on its branches, and every lamp a light.
///
/// The scene is dressed for what many small lights do. A light is only visible in what it lands on, so the
/// tree stands on a polished floor that carries a glint of every lamp, among glass baubles that reflect them,
/// in front of two pale walls that take their colour, and under a star that throws the tree's shadow onto
/// the corner. The first version was three cones on a black floor, and there was nothing in it for sixteen
/// lights to land on.
///
/// The fir is modelled in Blender — see Assets/CREDITS.md — and carries the places its lamps and baubles
/// hang as named empties, so they sit on the branch tips it actually has.
/// </summary>
public sealed class LampTreeScene : DemoScene
{
    private const int Lamps = 16;

    private const float Sequence = 5.5f;
    private const float Cycle = Sequence * 4f;
    private const float Strength = 1.7f;

    /// <summary>
    /// What each lamp is worth when all sixteen are burning: the same total light shared out, rather than
    /// sixteen times it. A room with four times the light in it is a white room, not a lit tree.
    /// </summary>
    private const float Share = 0.55f;

    // Seven colours, not eight: coprime with four, so every step of the quarters sequence lands on four
    // different colours.
    private static readonly Vector3[] Palette =
    [
        new(1.00f, 0.14f, 0.10f),
        new(1.00f, 0.55f, 0.12f),
        new(1.00f, 0.86f, 0.40f),
        new(0.18f, 1.00f, 0.30f),
        new(0.18f, 0.80f, 1.00f),
        new(0.26f, 0.36f, 1.00f),
        new(1.00f, 0.22f, 0.72f)
    ];

    private static readonly Vector4[] BaubleColours =
    [
        new(0.80f, 0.08f, 0.07f, 1f),
        new(0.95f, 0.72f, 0.30f, 1f),
        new(0.86f, 0.87f, 0.90f, 1f),
        new(0.10f, 0.22f, 0.70f, 1f),
        new(0.08f, 0.42f, 0.18f, 1f)
    ];

    private readonly PointLight[] _lights = new PointLight[Lamps];
    private readonly Material[] _bulbs = new Material[Lamps];
    private readonly Vector3[] _colour = new Vector3[Lamps];
    private readonly float[] _live = new float[Lamps];

    private Vector3[] _lampPlaces = [];
    private Vector3[] _baublePlaces = [];
    private float _top = 3.3f;
    private GltfModel? _fir;

    private string? _caption;

    public override string Title => "Sixteen lamps";

    public override string Summary => "Sixteen coloured point lights on a tree, and what they land on";

    public override string Notes =>
        """
        Sixteen lamps on the tree, and every one of them is a PointLight in Scene.Lights. Nothing is aimed,
        pooled or recycled: lamp eleven owns light eleven, and turning it on is its Intensity.

        What makes sixteen small lights readable is what they fall on, so look there rather than at the
        bulbs. Each glass bauble shows a coloured highlight for every lamp near it, in the right place,
        because each light is shaded separately. The polished floor carries a glint of each one. The walls
        take their colour where the branches let it through.

        Range is 1.6 and Decay is 2, which is why each lamp lights the branches round it and stops. The pools
        stay separate, and you can see where each one ends. With Range raised the tree lights evenly and
        the effect is gone, because sixteen unbounded lamps add up to one wash.

        The star is a seventeenth light, and the only one that casts shadows. A shadowed PointLight renders
        into six faces of a cube map, which is how the tree's silhouette reaches both walls of the corner at
        once. The bulbs and the star are emissive and brighter than white under Scene.LinearHdr, so bloom
        makes them glow without making the room glow with them.

        Four sequences, five and a half seconds each: a chase with a six-lamp tail, every fourth lamp
        stepping round, all sixteen twinkling out of step, and every lamp at once.
        """;

    public override SceneLook Look => SceneLook.Studio;

    public override bool Animates => true;

    public override bool FramesItself => true;

    public override bool DrivesCamera => true;

    public override string? Caption => _caption;

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(22);

    public override void Frame(Camera camera)
    {
        camera.Target = new Vector3(-0.3f, 1.55f, -0.2f);
        camera.Distance = 6.4f;
        camera.Yaw = 0.62f;
        camera.Pitch = 0.10f;
        camera.FieldOfView = 48f;
        camera.NearPlane = 0.2f;
        camera.FarPlane = 60f;
    }

    public override void Stage(Scene scene)
    {
        Load();

        scene.Background = Color.FromRgb(5, 5, 8);
        scene.LinearHdr = true;
        scene.Exposure = 1.15f;
        scene.HdrBloomThreshold = 1.6f;
        scene.BloomIntensity = 0.45f;
        scene.BloomRadius = 12f;
        scene.MaxShadowedLights = 1;
        scene.ShadowMapSize = 1024;

        scene.Lights.Clear();

        for (var i = 0; i < Lamps; i++)
        {
            _lights[i] = new PointLight
            {
                Position = _lampPlaces[i],
                Color = _colour[i],
                Intensity = 0f,
                Range = 1.6f,
                Decay = 2f
            };

            scene.Lights.Add(_lights[i]);
        }

        scene.Lights.Add(new PointLight
        {
            Position = new Vector3(0f, _top + 0.14f, 0f),
            Color = new Vector3(1.00f, 0.84f, 0.58f),
            Intensity = 1.1f,
            Range = 7f,
            Decay = 2f,
            CastsShadows = true
        });

        // Moonlight through a window somewhere to the right, cool and faint, so the room has edges between the
        // pools of lamplight.
        scene.Lights.Add(new DirectionalLight
        {
            Direction = Vector3.Normalize(new Vector3(-0.7f, -0.35f, -0.55f)),
            Color = new Vector3(0.55f, 0.66f, 1.00f),
            Intensity = 0.16f,
            Ambient = 0f
        });

        scene.Environment = new EnvironmentLight
        {
            SkyColor = new Vector3(0.020f, 0.021f, 0.030f),
            GroundColor = new Vector3(0.012f, 0.010f, 0.009f)
        };

        var oak = Room.Oak();
        var plaster = Room.Plaster();

        scene.Children.Add(new MeshNode(Primitives.Box(9f, 0.2f, 9f), Projected(oak, new Vector3(0.62f), UvSource.PlanarY, 0.45f, 0.32f))
        {
            Name = "floor",
            Position = new Vector3(0.8f, -0.1f, 0.8f),
            IsPickable = false
        });

        var wall = Projected(plaster, new Vector3(0.52f, 0.50f, 0.47f), UvSource.Triplanar, 0.6f, 1f);
        scene.Children.Add(new MeshNode(Primitives.Box(9f, 4.2f, 0.16f), wall)
        {
            Name = "back wall",
            Position = new Vector3(0.8f, 2.1f, -2.1f),
            IsPickable = false
        });
        scene.Children.Add(new MeshNode(Primitives.Box(0.16f, 4.2f, 9f), wall)
        {
            Name = "side wall",
            Position = new Vector3(-2.4f, 2.1f, 2.3f),
            IsPickable = false
        });

        // A ceiling, for the star to throw the top of the tree onto.
        scene.Children.Add(new MeshNode(Primitives.Box(9f, 0.16f, 9f), wall)
        {
            Name = "ceiling",
            Position = new Vector3(0.8f, 4.28f, 2.3f),
            IsPickable = false
        });
    }

    public override Node BuildSubject()
    {
        Load();

        var root = new Node { Name = "tree" };

        if (_fir is not null)
        {
            if (_fir.Materials.Find("Ava3DNeedles") is { } needles)
            {
                // Nordmann fir is nearly black-green with a waxy top surface: dark enough that a lamp's pool on
                // it is coloured rather than green, and shiny enough to glint.
                needles.BaseColor = new Vector4(0.014f, 0.045f, 0.024f, 1f);
                needles.Roughness = 0.5f;
            }

            if (_fir.Materials.Find("Ava3DBark") is { } bark)
            {
                bark.BaseColor = new Vector4(0.07f, 0.045f, 0.03f, 1f);
                bark.Roughness = 0.9f;
            }

            foreach (var child in _fir.Root.Children.ToList())
                root.Children.Add(child);
        }

        // The inside of the tree. A fir is dense enough that nothing is seen through it but more fir in shadow,
        // and modelling that density in needles would triple the file; a dark cone inside the branches reads
        // the same from the outside, and the lamps' pools still land on the branches in front of it.
        //
        // Unlit, so a lamp does not light it: a shaded cone takes a smooth gradient of each lamp's colour, and
        // a smooth gradient in the middle of a tree reads as a lampshade.
        root.Children.Add(new MeshNode(Primitives.Cylinder(0.03f, 0.80f, 2.70f, 24), new Material
        {
            BaseColor = new Vector4(0.004f, 0.012f, 0.007f, 1f),
            Unlit = true
        })
        {
            Name = "inner foliage",
            Position = new Vector3(0f, 0.42f + 2.70f / 2f, 0f)
        });

        // A stand, and presents at its foot, wrapped glossy so they carry the lamps' colours too.
        root.Children.Add(new MeshNode(Primitives.Cylinder(0.30f, 0.36f, 0.34f, 32), new Material
        {
            BaseColor = new Vector4(0.30f, 0.03f, 0.03f, 1f),
            Roughness = 0.35f
        })
        {
            Name = "stand",
            Position = new Vector3(0f, 0.17f, 0f)
        });

        Present(root, new Vector3(0.95f, 0f, 0.75f), new Vector3(0.55f, 0.42f, 0.50f), 0.4f, new Vector4(0.55f, 0.04f, 0.05f, 1f));
        Present(root, new Vector3(-0.35f, 0f, 1.05f), new Vector3(0.44f, 0.30f, 0.44f), -0.3f, new Vector4(0.06f, 0.20f, 0.45f, 1f));
        Present(root, new Vector3(0.40f, 0f, 1.35f), new Vector3(0.30f, 0.22f, 0.30f), 0.9f, new Vector4(0.80f, 0.68f, 0.52f, 1f));
        Present(root, new Vector3(-1.05f, 0f, 0.35f), new Vector3(0.62f, 0.26f, 0.40f), 0.15f, new Vector4(0.05f, 0.30f, 0.12f, 1f));

        var bulb = Primitives.Sphere(0.032f, 12, 8);

        for (var i = 0; i < Lamps; i++)
        {
            // Lit, black, and emissive, so the bulb can be brighter than white and bloom. A bulb shaded like a
            // stone would have a dark side, which a light source does not.
            _bulbs[i] = new Material
            {
                BaseColor = new Vector4(0.02f, 0.02f, 0.02f, 1f),
                Roughness = 0.3f,
                EmissiveColor = _colour[i] * 0.2f
            };

            root.Children.Add(new MeshNode(bulb, _bulbs[i])
            {
                Name = $"lamp {i}",
                Position = _lampPlaces[i],
                CastsShadow = false
            });
        }

        var ball = Primitives.Sphere(0.085f, 28, 18);
        var cap = Primitives.Cylinder(0.018f, 0.018f, 0.03f, 10);
        var gold = new Material { BaseColor = new Vector4(0.95f, 0.74f, 0.36f, 1f), Metallic = 1f, Roughness = 0.3f };

        // Glass-bright metal, a little rough, so a lamp's reflection in it is a soft coloured spot rather than
        // a pinprick nobody can see.
        var finishes = BaubleColours.Select(colour => new Material { BaseColor = colour, Metallic = 1f, Roughness = 0.16f }).ToArray();

        for (var i = 0; i < _baublePlaces.Length; i++)
        {
            root.Children.Add(new MeshNode(ball, finishes[i % finishes.Length]) { Name = $"bauble {i}", Position = _baublePlaces[i] });
            root.Children.Add(new MeshNode(cap, gold) { Position = _baublePlaces[i] + new Vector3(0f, 0.095f, 0f) });
        }

        // The star: a flat five-pointed prism, emissive well past white.
        root.Children.Add(new MeshNode(Star(0.19f, 0.08f, 0.035f), new Material
        {
            BaseColor = new Vector4(0.05f, 0.04f, 0.02f, 1f),
            EmissiveColor = new Vector3(1.00f, 0.84f, 0.50f) * 5f
        })
        {
            Name = "star",
            Position = new Vector3(0f, _top + 0.14f, 0f),
            CastsShadow = false
        });

        return root;
    }

    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        var t = (float)elapsed % Cycle;
        var beat = t % Sequence;

        Array.Clear(_live);
        var share = 1f;

        if (t < Sequence)
        {
            var head = (int)MathF.Floor(beat * 3.6f);
            ReadOnlySpan<float> tail = [1f, 0.68f, 0.46f, 0.30f, 0.20f, 0.13f];

            for (var k = 0; k < tail.Length; k++)
                Burn(head - k, tail[k]);

            _caption = "Chase — one lamp and a six-lamp tail.";
        }
        else if (t < Sequence * 2f)
        {
            var phase = (int)MathF.Floor(beat * 2.2f);

            for (var k = 0; k < 4; k++)
                Burn(phase + k * (Lamps / 4), 1f);

            _caption = "Quarters — every fourth lamp, four separate pools at once.";
        }
        else if (t < Sequence * 3f)
        {
            for (var i = 0; i < Lamps; i++)
            {
                var period = 1.4f + Hash(i * 131) * 1.9f;
                var step = MathF.Floor(beat / period + Hash(i * 977));

                Burn(i, MathF.Max(MathF.Sin((beat / period + Hash(i * 977) - step) * MathF.PI), 0f));
            }

            _caption = "Twinkle — sixteen lamps, sixteen periods, nothing in step.";
        }
        else
        {
            for (var i = 0; i < Lamps; i++)
                Burn(i, 0.72f + 0.28f * MathF.Sin(beat * 1.6f - i * 0.55f));

            share = Share;
            _caption = "All — every lamp on the tree at once.";
        }

        for (var i = 0; i < Lamps; i++)
        {
            var live = _live[i];

            _lights[i].Intensity = Strength * share * live;
            _bulbs[i].EmissiveColor = _colour[i] * (0.15f + 7f * live);
        }

        // A slow swing across the corner, so the reflections move in the baubles and the floor.
        camera.Yaw = 0.62f + MathF.Sin((float)elapsed * 0.11f) * 0.38f;

        scene.Invalidate();
    }

    /// <summary>
    /// Reads the fir once, and from its empties picks where sixteen lamps and the baubles go. The lamps are
    /// taken evenly by height from the branch tips the model offers, and numbered bottom to top, so the chase
    /// climbs the tree.
    /// </summary>
    private void Load()
    {
        if (_lampPlaces.Length > 0)
            return;

        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://Ava3D.Demo/Assets/fir.glb"));
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            _fir = GltfLoader.LoadModel(memory.ToArray(), "fir");
        }
        catch
        {
            _fir = null;
        }

        var tips = new List<Vector3>();
        var baubles = new List<Vector3>();

        if (_fir is not null)
        {
            foreach (var node in _fir.Root.Children.ToList())
            {
                if (node.Name?.StartsWith("Lamp.", StringComparison.Ordinal) == true)
                    tips.Add(node.Position);
                else if (node.Name?.StartsWith("Bauble.", StringComparison.Ordinal) == true)
                    baubles.Add(node.Position);
                else
                    continue;

                _fir.Root.Children.Remove(node);
            }

            if (_fir.Root.Find("NeedlesHigh") is { } crown)
                _top = crown.WorldBounds.Max.Y;
        }

        // Without the model there is still a tree's worth of places, on a cone.
        if (tips.Count < Lamps)
            for (var i = tips.Count; i < Lamps * 2; i++)
            {
                var h = 0.6f + i / (Lamps * 2f) * 2.5f;
                var r = 1.3f * (1f - (h - 0.4f) / 2.9f) + 0.1f;
                tips.Add(new Vector3(MathF.Cos(i * 2.39996f) * r, h, MathF.Sin(i * 2.39996f) * r));
            }

        tips.Sort((a, b) => a.Y.CompareTo(b.Y));

        _lampPlaces = new Vector3[Lamps];
        for (var i = 0; i < Lamps; i++)
        {
            _lampPlaces[i] = tips[(int)MathF.Round(i * (tips.Count - 1) / (Lamps - 1f))];
            _colour[i] = Palette[i % Palette.Length];
        }

        _baublePlaces = [.. baubles];
    }

    private void Burn(int lamp, float strength)
    {
        lamp = ((lamp % Lamps) + Lamps) % Lamps;
        _live[lamp] = MathF.Max(_live[lamp], strength);
    }

    private static void Present(Node root, Vector3 at, Vector3 size, float turn, Vector4 wrap)
    {
        var box = new Node { Position = at + new Vector3(0f, size.Y / 2f, 0f), Rotation = Quaternion.CreateFromYawPitchRoll(turn, 0f, 0f) };
        var ribbon = new Material { BaseColor = new Vector4(0.92f, 0.76f, 0.40f, 1f), Metallic = 1f, Roughness = 0.28f };

        box.Children.Add(new MeshNode(Primitives.Box(size.X, size.Y, size.Z), new Material { BaseColor = wrap, Roughness = 0.34f }));
        box.Children.Add(new MeshNode(Primitives.Box(size.X + 0.01f, size.Y + 0.01f, 0.05f), ribbon));
        box.Children.Add(new MeshNode(Primitives.Box(0.05f, size.Y + 0.01f, size.Z + 0.01f), ribbon));
        root.Children.Add(box);
    }

    /// <summary>A five-pointed star, flat, facing +Z, with its sides closed.</summary>
    private static Mesh Star(float outer, float inner, float depth)
    {
        var rim = new Vector3[10];
        for (var i = 0; i < 10; i++)
        {
            var a = MathF.PI / 2f + i * MathF.PI / 5f;
            var r = i % 2 == 0 ? outer : inner;
            rim[i] = new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, 0f);
        }

        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<uint>();

        foreach (var side in new[] { 1f, -1f })
        {
            var centre = (uint)positions.Count;
            positions.Add(new Vector3(0f, 0f, side * depth));
            normals.Add(new Vector3(0f, 0f, side));

            foreach (var point in rim)
            {
                positions.Add(point);
                normals.Add(Vector3.Normalize(new Vector3(point.X, point.Y, side * outer * 0.8f)));
            }

            for (uint i = 0; i < 10; i++)
            {
                var a = centre + 1 + i;
                var b = centre + 1 + (i + 1) % 10;
                if (side > 0)
                    indices.AddRange([centre, a, b]);
                else
                    indices.AddRange([centre, b, a]);
            }
        }

        return new Mesh { Positions = [.. positions], Normals = [.. normals], Indices = [.. indices] };
    }

    private static Material Projected(Room.Surface surface, Vector3 tint, UvSource source, float density, float roughness) => new()
    {
        BaseColorTexture = surface.BaseColor,
        MetallicRoughnessTexture = surface.MetallicRoughness,
        NormalTexture = surface.Normal,
        BaseColor = new Vector4(tint, 1f),
        Roughness = roughness,
        UvSource = source,
        UvSpace = MappingSpace.World,
        UvDensity = density,
        UvSharpness = 6f
    };

    /// <summary>A deterministic 0..1 from an integer, so the twinkle is the same on every run and backend.</summary>
    private static float Hash(int value)
    {
        var h = (uint)value;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        h *= 3266489917u;
        h ^= h >> 16;
        return h / (float)uint.MaxValue;
    }
}
