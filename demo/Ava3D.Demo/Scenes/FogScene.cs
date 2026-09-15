using System.Numerics;
using Avalonia.Media;
using Avalonia.Platform;
using Ava3D.Demo.Textures;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A spruce forest just after rain: a walk down a wet path while the mist lifts and the sun comes through.
///
/// Fog is a property of distance, so the scene is built out of distance: rows of trunks one behind another
/// for sixty metres, and a camera walking between them. With the mist thick, the third row is already
/// gone. As FogEnd moves out the forest comes back a row at a time, which is the whole of what the setting
/// does, shown on something whose depth anyone can read at a glance.
///
/// The pieces come from <c>tools/models/build-forest.py</c> — one trunk, one crown, a fern, three rocks, a
/// log and a stump — and are placed here from a seed as instances, so a hundred trees are three draws. The
/// bark, leaf litter and moss are Poly Haven photographs (CC0, see Assets/CREDITS.md), projected rather than
/// unwrapped.
/// </summary>
public sealed class FogScene : DemoScene
{
    private const float Cycle = 36f;
    private const float WalkSpeed = 0.62f;

    /// <summary>
    /// The mist's colour as it appears on screen, and the background's. The fog itself is given this colour
    /// converted to linear — see <see cref="Stage"/> — which is what makes the far rows of trees disappear
    /// into the sky exactly.
    /// </summary>
    private static readonly Color Mist = Color.FromRgb(118, 130, 132);

    private static readonly Vector3 SunDirection = Vector3.Normalize(new Vector3(-0.30f, -0.40f, 0.87f));

    private DirectionalLight _sun = null!;
    private EnvironmentLight _sky = null!;
    private readonly List<(SpriteNode Sprite, Vector3 Home, float Drift)> _wisps = [];
    private readonly List<Material> _shafts = [];
    private string? _caption;

    public override string Title => "Fog";

    public override string Summary => "A spruce forest after rain, and the mist lifting off it";

    public override string Notes =>
        """
        Scene.FogColor, FogStart and FogEnd fade everything into one colour by its distance from the camera.
        Nothing nearer than FogStart is touched, anything past FogEnd is the fog colour exactly, and between
        them the mix is linear. They are scene properties rather than material ones, because fog is a fact
        about the air between the camera and a surface, not about the surface.

        The walk starts in thick mist, with FogEnd at 14 metres, so the forest is two rows deep. Then the
        mist lifts. FogEnd moves out to 60 metres and the rows come back one behind another, and then it
        closes in again. Watch a trunk thirty metres away: it is invisible, then a silhouette, then bark.

        FogColor is linear light, like every other colour on a scene, and the default pipeline mixes it
        after the tone map, so it appears as its own sRGB encoding at any exposure. To make distant trees
        vanish into Scene.Background exactly, give the fog the background's colour converted to linear,
        each channel (byte / 255)^2.2. That is what this scene does. The bytes divided by 255 would leave
        every far tree a pale ghost against a darker sky. With Scene.LinearHdr on, fog is mixed in as
        light, before exposure and the tone curve.

        Fog applies to everything drawn: the light shafts fade with distance, the drifting wisps of mist
        fade, and so does the sun's reflection in the puddles. The sun itself gets stronger as the mist
        lifts. That is DirectionalLight.Intensity rather than a fog setting, and it is there because it is
        what a morning after rain looks like.

        On the CPU renderer fog is computed per vertex rather than per pixel, so a large flat surface fogs
        from its corners. The ground here is one quad sixty metres across, which is the worst case, and the
        stats panel says which renderer is drawing.
        """;

    public override SceneLook Look => SceneLook.Plain;

    public override bool Animates => true;

    public override bool FramesItself => true;

    public override bool DrivesCamera => true;

    public override string? Caption => _caption;

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(Cycle);

    public override void Frame(Camera camera)
    {
        camera.FieldOfView = 58f;
        camera.NearPlane = 0.1f;
        camera.FarPlane = 140f;
        Walk(camera, 0f);
    }

    public override void Stage(Scene scene)
    {
        // FogColor is linear light, like every colour on a scene, and appears as its own sRGB encoding. So the
        // fog that matches a background is the background's bytes decoded: bytes over 255 would come out
        // lighter than the sky, and the far trees would stand out against it as pale ghosts.
        scene.Background = Mist;
        scene.FogColor = new Vector3(Linear(Mist.R), Linear(Mist.G), Linear(Mist.B));
        scene.FogStart = 1.5f;
        scene.FogEnd = 14f;

        // The default pipeline, on purpose. It mixes fog after the tone map, so the fog's colour on screen does
        // not move with the exposure or the tone curve and stays the background's. Linear HDR mixes fog in as
        // light, before both.
        scene.LinearHdr = false;

        scene.Lights.Clear();
        _sun = new DirectionalLight
        {
            Direction = SunDirection,
            Color = new Vector3(1.00f, 0.90f, 0.74f),
            Intensity = 0.5f,
            Ambient = 0f,
            CastsShadows = true,
            ShadowCasterBounds = new BoundingBox(new Vector3(-16f, -1f, -44f), new Vector3(16f, 17f, 14f))
        };
        scene.Lights.Add(_sun);
        scene.ShadowMapSize = 2048;

        // Overcast: a bright grey sky that is most of the light there is, and a dark wet ground under it.
        _sky = new EnvironmentLight
        {
            SkyColor = new Vector3(0.42f, 0.47f, 0.50f),
            GroundColor = new Vector3(0.05f, 0.055f, 0.04f)
        };
        scene.Environment = _sky;
    }

    public override Node BuildSubject()
    {
        var root = new Node { Name = "forest" };
        var model = LoadModel();

        var bark = Photo("pine_bark", new Vector3(0.62f, 0.58f, 0.55f), 0.55f, UvSource.Triplanar, 1.3f);
        var litter = Photo("forest_leaves_04", new Vector3(0.36f, 0.31f, 0.25f), 0.8f, UvSource.PlanarY, 0.45f);
        var moss = Photo("mossy_rock", new Vector3(0.75f), 0.6f, UvSource.Triplanar, 0.9f);
        var needles = new Material { BaseColor = new Vector4(0.030f, 0.055f, 0.035f, 1f), Roughness = 0.65f };
        var fronds = new Material { BaseColor = new Vector4(0.050f, 0.115f, 0.035f, 1f), Roughness = 0.42f };

        // The ground: leaf litter, damp, and wide enough that its edge is always in the fog.
        root.Children.Add(new MeshNode(Primitives.Plane(140f, 140f), litter)
        {
            Name = "ground",
            Position = new Vector3(0f, 0f, -30f),
            IsPickable = false,
            CastsShadow = false
        });

        // Puddles on the path: black, glass-smooth, and so a picture of the sky.
        // Alpha-blended, with the rim fading to nothing, so each one is a patch where the ground is under water
        // rather than a disc laid on it.
        var water = new Material
        {
            BaseColor = new Vector4(0.030f, 0.028f, 0.024f, 0.92f),
            Roughness = 0.04f,
            Blend = BlendMode.Alpha,
            DepthWrite = false
        };
        var random = new Random(29);
        for (var i = 0; i < 9; i++)
        {
            var z = 4f - i * 5.2f - (float)random.NextDouble() * 2f;
            root.Children.Add(new MeshNode(Puddle(random, 0.5f + (float)random.NextDouble() * 1.1f), water)
            {
                Name = $"puddle {i}",
                Position = new Vector3(PathX(z) + ((float)random.NextDouble() - 0.5f) * 1.4f, 0.012f, z),
                CastsShadow = false
            });
        }

        if (model is not null)
        {
            var trees = Scatter(random, 110, new Vector2(-26f, -80f), new Vector2(26f, 14f), 2.3f, clearing: 2.3f);

            // Every trunk in full, and a full crown only on the trees near enough to the walk to show one. The
            // rest carry the sparse crown; past twenty-odd metres the fog leaves nothing but its outline.
            bool Near(Spot tree) => tree.At.Z > -22f && MathF.Abs(tree.At.X - PathX(tree.At.Z)) < 11f;

            root.Children.Add(Instanced(model, "Trunk", bark, trees.Select(t => Place(t.At, t.Turn, t.Scale))));
            root.Children.Add(Instanced(model, "Crown", needles, trees.Where(Near).Select(t => Place(t.At, t.Turn, t.Scale))));
            root.Children.Add(Instanced(model, "CrownFar", needles, trees.Where(t => !Near(t)).Select(t => Place(t.At, t.Turn, t.Scale))));

            var ferns = Scatter(random, 90, new Vector2(-9f, -50f), new Vector2(9f, 10f), 0.9f, clearing: 1.3f);
            root.Children.Add(Instanced(model, "Fern", fronds, ferns.Select(f => Place(f.At, f.Turn, 0.55f + f.Scale * 0.6f))));

            for (var variant = 0; variant < 3; variant++)
            {
                var rocks = Scatter(random, 5, new Vector2(-12f, -45f), new Vector2(12f, 8f), 3f, clearing: 1.8f);
                root.Children.Add(Instanced(model, $"Rock.{variant}", moss, rocks.Select(r => Place(r.At, r.Turn, 0.35f + r.Scale * 0.8f))));
            }

            root.Children.Add(Instanced(model, "Log", bark, [Place(new Vector3(-3.6f, 0f, -11f), 0.35f, 1f)]));
            root.Children.Add(Instanced(model, "Stump", bark, [Place(new Vector3(3.2f, 0f, -4.5f), 1.1f, 1f), Place(new Vector3(-4.4f, 0f, -24f), 2.4f, 1.2f)]));
        }

        // Shafts of sun through the gaps, drawn as faint additive planes along the sun's direction. They are
        // what makes a mist visible as air rather than as a grey filter over the picture.
        var shaftTexture = Shaft();
        for (var i = 0; i < 8; i++)
        {
            var z = 2f - i * 4.6f - (float)random.NextDouble() * 2f;
            var x = PathX(z) + ((float)random.NextDouble() - 0.5f) * 9f;
            // Alpha rather than additive. Fog mixes a surface towards the mist's colour, and an additive surface
            // then adds that colour on top of the mist behind it: every distant shaft came out solid white.
            var material = new Material
            {
                BaseColorTexture = shaftTexture,
                BaseColor = new Vector4(1.00f, 0.95f, 0.82f, 0f),
                Unlit = true,
                Blend = BlendMode.Alpha,
                DepthWrite = false,
                Cull = CullMode.None
            };
            _shafts.Add(material);
            root.Children.Add(new MeshNode(Beam(new Vector3(x, 0f, z), 0.6f + (float)random.NextDouble() * 0.9f, 20f), material)
            {
                Name = $"shaft {i}",
                CastsShadow = false,
                IsPickable = false
            });
        }

        // Wisps of low mist drifting between the trunks.
        var cloud = Billboards.Cloud(256, 128, 14);
        for (var i = 0; i < 16; i++)
        {
            var z = 4f - i * 3.4f;
            var home = new Vector3(((float)random.NextDouble() - 0.5f) * 22f, 0.7f + (float)random.NextDouble() * 1.6f, z);
            var wisp = new SpriteNode
            {
                Texture = cloud,
                Position = home,
                Size = new Vector2(7f + (float)random.NextDouble() * 5f, 2.2f + (float)random.NextDouble() * 1.4f),
                Color = new Vector3(0.86f, 0.89f, 0.89f),
                Opacity = 0.2f,
                Blend = BlendMode.Alpha,
                DepthWrite = false,
                RenderOrder = 1
            };
            _wisps.Add((wisp, home, 0.15f + (float)random.NextDouble() * 0.25f));
            root.Children.Add(wisp);
        }

        return root;
    }

    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        var t = (float)(elapsed % Cycle);

        // Thick; lifting; clear; closing in again.
        var lift = Smooth((t - 5f) / 12f) * (1f - Smooth((t - 29f) / 6f));

        scene.FogEnd = 14f + lift * 46f;
        _sun.Intensity = 0.3f + lift * 1.25f;
        _sky.SkyColor = Vector3.Lerp(new Vector3(0.42f, 0.47f, 0.50f), new Vector3(0.55f, 0.58f, 0.58f), lift);

        foreach (var shaft in _shafts)
        {
            shaft.BaseColor = shaft.BaseColor with { W = 0.22f * lift };
        }

        foreach (var (sprite, home, drift) in _wisps)
        {
            sprite.Position = home + new Vector3(MathF.Sin((float)elapsed * 0.05f * drift * 6f) * 3f, 0f, 0f);
            sprite.Opacity = 0.24f * (1f - 0.7f * lift);
        }

        _caption = t switch
        {
            < 5f => "Just after rain. The mist ends the forest two rows in.",
            < 17f => "The mist lifts. As FogEnd moves out, the rows come back one behind another.",
            < 29f => "Sixty metres of forest, and the sun through it.",
            _ => "And it closes in again."
        };

        Walk(camera, t);
        scene.Invalidate();
    }

    /// <summary>The walker: down the path at a slow pace, eyes at 1.65 m, looking a little ahead of their feet.</summary>
    private static void Walk(Camera camera, float t)
    {
        var z = 8f - t * WalkSpeed;
        var bob = MathF.Sin(t * 5.2f) * 0.015f;
        var eye = new Vector3(PathX(z) + 0.15f, 1.65f + bob, z);
        var ahead = z - 9f;
        var look = new Vector3(PathX(ahead) + MathF.Sin(t * 0.21f) * 0.8f, 1.45f, ahead);
        camera.LookFrom(eye, look);
    }

    /// <summary>The path's line: a gentle meander down the middle of the forest.</summary>
    private static float PathX(float z) => 1.2f * MathF.Sin(z * 0.07f) + 0.5f * MathF.Sin(z * 0.19f + 1f);

    private readonly record struct Spot(Vector3 At, float Turn, float Scale);

    /// <summary>
    /// Up to <paramref name="count"/> places in an area, no two closer than <paramref name="spacing"/> and
    /// none within <paramref name="clearing"/> of the path.
    /// </summary>
    private static List<Spot> Scatter(Random random, int count, Vector2 min, Vector2 max, float spacing, float clearing)
    {
        var spots = new List<Spot>();
        for (var attempt = 0; attempt < count * 40 && spots.Count < count; attempt++)
        {
            var x = min.X + (float)random.NextDouble() * (max.X - min.X);
            var z = min.Y + (float)random.NextDouble() * (max.Y - min.Y);

            if (MathF.Abs(x - PathX(z)) < clearing)
                continue;

            var at = new Vector3(x, 0f, z);
            if (spots.Any(s => Vector3.DistanceSquared(s.At, at) < spacing * spacing))
                continue;

            spots.Add(new Spot(at, (float)random.NextDouble() * MathF.Tau, 0.8f + (float)random.NextDouble() * 0.45f));
        }

        return spots;
    }

    private static MeshInstance Place(Vector3 at, float turn, float scale) =>
        MeshInstance.At(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn), scale);

    private static Node Instanced(GltfModel model, string name, Material material, IEnumerable<MeshInstance> instances)
    {
        if (model.Root.Find<MeshNode>(name) is not { Mesh: { } mesh })
            return new Node { Name = name };

        return new MeshNode(mesh, material)
        {
            Name = name,
            Instances = [.. instances]
        };
    }

    private static GltfModel? LoadModel()
    {
        try
        {
            return GltfLoader.LoadModel(Read("forest.glb"), "forest");
        }
        catch
        {
            return null;
        }
    }

    private static byte[] Read(string file)
    {
        using var stream = AssetLoader.Open(new Uri($"avares://Ava3D.Demo/Assets/{file}"));
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>A photographed surface, projected: its colour and normal maps, at a density in repeats per metre.</summary>
    private static Material Photo(string name, Vector3 tint, float roughness, UvSource source, float density)
    {
        var material = new Material
        {
            BaseColor = new Vector4(tint, 1f),
            Roughness = roughness,
            UvSource = source,
            UvSpace = MappingSpace.World,
            UvDensity = density,
            UvSharpness = 6f
        };

        try
        {
            material.BaseColorTexture = Texture.FromEncoded(Read($"forest/{name}_diff.jpg"), name);
            material.NormalTexture = Texture.FromEncoded(Read($"forest/{name}_nor_gl.jpg"), name + " normal");
        }
        catch
        {
            // A missing photograph leaves the tint, which is still a forest in a fog.
        }

        return material;
    }

    /// <summary>An irregular flat disc, for a puddle.</summary>
    private static Mesh Puddle(Random random, float radius)
    {
        // A centre, an inner ring at full water and an outer ring faded out.
        const int Rim = 28;
        var positions = new Vector3[Rim * 2 + 1];
        var colours = new Vector4[positions.Length];
        var indices = new List<uint>();
        var phase = (float)random.NextDouble() * 10f;

        positions[0] = Vector3.Zero;
        colours[0] = Vector4.One;
        for (var i = 0; i < Rim; i++)
        {
            var a = i / (float)Rim * MathF.Tau;
            var r = radius * (1f + 0.28f * MathF.Sin(a * 2f + phase) + 0.12f * MathF.Sin(a * 5f + phase * 2f));
            var edge = new Vector3(MathF.Cos(a) * 1.4f, 0f, MathF.Sin(a));
            positions[1 + i] = edge * r * 0.72f;
            positions[1 + Rim + i] = edge * r;
            colours[1 + i] = Vector4.One;
            colours[1 + Rim + i] = new Vector4(1f, 1f, 1f, 0f);

            var next = (i + 1) % Rim;
            uint inner = (uint)(1 + i), innerNext = (uint)(1 + next), outer = (uint)(1 + Rim + i), outerNext = (uint)(1 + Rim + next);
            indices.AddRange([0, innerNext, inner]);
            indices.AddRange([inner, innerNext, outerNext, inner, outerNext, outer]);
        }

        return new Mesh
        {
            Positions = positions,
            Normals = [.. positions.Select(_ => Vector3.UnitY)],
            Colors = colours,
            Indices = [.. indices]
        };
    }

    /// <summary>A long quad from the ground up towards the sun, facing across the path.</summary>
    private static Mesh Beam(Vector3 foot, float width, float length)
    {
        var up = -SunDirection;
        var side = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ)) * width;
        var top = foot + up * length;

        return new Mesh
        {
            Positions = [foot - side, foot + side, top + side, top - side],
            Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            TexCoords = [new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)],
            Indices = [0, 1, 2, 0, 2, 3]
        };
    }

    /// <summary>White, with its alpha soft across the width and faded at both ends, for the shafts.</summary>
    private static Texture Shaft()
    {
        const int Width = 32, Height = 128;
        var pixels = new byte[Width * Height * 4];
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var u = (x + 0.5f) / Width * 2f - 1f;
            var v = (y + 0.5f) / Height;
            var across = MathF.Max(0f, 1f - u * u);
            var along = Smooth(v / 0.25f) * (1f - Smooth((v - 0.55f) / 0.45f));
            var i = (y * Width + x) * 4;
            pixels[i] = pixels[i + 1] = pixels[i + 2] = 255;
            pixels[i + 3] = (byte)(255f * across * across * along);
        }

        return Texture.FromPixels(pixels, Width, Height, "shaft", TextureWrap.ClampToEdge);
    }

    private static float Linear(byte channel) => MathF.Pow(channel / 255f, 2.2f);

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
