using System.Numerics;
using Ava3D.Demo.Textures;
using Avalonia.Media;
using Avalonia.Platform;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// The three kinds of light, side by side: three bays, the same marble bust in each, and one light apiece.
///
/// Side by side rather than one after another, because what tells the kinds apart is a comparison. A sun's
/// shadows are parallel and a spot's fan out from a point; a bulb's light fades across the floor and a sun's
/// does not. Each is obvious next to the other two and easy to miss on its own.
///
/// Each bay also draws what the light is, not only what it does: the sun's rays as parallel lines through
/// the open roof, the circle where the bulb's range meets the floor, and the spot's cone. A light has no
/// shape of its own, so without these the watcher is left to infer the thing the scene is about.
/// </summary>
public sealed class LightTypesScene : DemoScene
{
    private const float BayWidth = 4.4f;
    private const float BayDepth = 3.6f;
    private const float WallHeight = 3.0f;
    private const float Wall = 0.14f;
    private const float Porch = 1.6f;
    private const float PlinthHeight = 0.85f;
    private const float PlinthZ = -0.55f;
    private const float BustHeight = 0.95f;

    private const float BulbHeight = 2.15f;
    private const float BulbRange = 3.0f;

    private DirectionalLight _sun = null!;
    private PointLight _bulb = null!;
    private SpotLight _spot = null!;

    private Node _bulbFixture = null!;
    private LineNode _cord = null!, _rays = null!, _reach = null!, _cone = null!;
    private Node _spotFixture = null!;

    public override string Title => "Light types";

    public override string Summary => "Directional, point and spot, side by side";

    public override string Notes =>
        """
        Three kinds of light, one to a bay, lighting the same bust. Each one is an entry in Scene.Lights,
        and a scene can have as many of each as it likes.

        DirectionalLight has a direction and no position. Its rays arrive parallel, so every shadow in
        the left bay points the same way, and the floor is as bright at the back as at the front. It is
        the sun. It only reaches this bay because the other two have a roof, and the roof only stops it
        because the sun casts shadows.

        PointLight has a position and no direction. It shines every way at once and fades with distance.
        Range is where it reaches exactly zero, and the circle on the floor is where that sphere meets
        the floor. Decay 2 is physical inverse-square. Watch the lit side of the bust follow the bulb.

        SpotLight has a position, a direction and a cone. Everything inside InnerConeDegrees is fully
        lit, nothing outside OuterConeDegrees is lit at all, and the edge between them is soft. Its
        shadows spread out from the lamp, so they are longer the further they fall.

        There is a fourth kind, and it is in every bay. EnvironmentLight is light from everywhere at once,
        the sky and the ground. It has no direction or position, and it is what keeps the unlit side of
        each bust from going black. A scene has one.

        Two of the three cast shadows here, the sun and the spot. Scene.MaxShadowedLights allows up to
        two, and ShadowPriority decides which lights get them. The bulb could cast too; a point light's
        shadow is six faces of a cube map.
        """;

    public override SceneLook Look => SceneLook.Studio;

    public override bool Animates => true;

    public override bool FramesItself => true;

    public override bool DrivesCamera => true;

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(16);

    public override void Frame(Camera camera)
    {
        camera.Target = new Vector3(0f, 1.95f, 0.4f);
        camera.Distance = 12.2f;
        camera.Yaw = 0f;
        camera.Pitch = 0.10f;
        camera.FieldOfView = 46f;
        camera.NearPlane = 0.5f;
        camera.FarPlane = 80f;
    }

    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(9, 11, 17);
        scene.Lights.Clear();
        scene.MaxShadowedLights = 2;
        scene.ShadowMapSize = 2048;

        _sun = new DirectionalLight
        {
            Direction = SunDirection(0f),
            Color = new Vector3(1.00f, 0.88f, 0.70f),
            Intensity = 3.0f,
            Ambient = 0.01f,
            CastsShadows = true,
            ShadowPriority = 2
        };

        _bulb = new PointLight
        {
            Position = BulbPosition(0f),
            Color = new Vector3(1.00f, 0.74f, 0.44f),
            // Not brighter. A side wall is seen edge-on, so any of it this lamp takes to white is a thin white
            // strip beside the next bay, and that reads as light coming through the wall. See BulbPosition.
            Intensity = 3.0f,
            Range = BulbRange,
            Decay = 2f
        };

        _spot = new SpotLight
        {
            Position = new Vector3(BayWidth, WallHeight - 0.25f, 0.55f),
            Direction = SpotDirection(0f),
            Color = new Vector3(0.82f, 0.90f, 1.00f),
            Intensity = 12f,
            Range = 7f,
            InnerConeDegrees = 15f,
            OuterConeDegrees = 25f,
            CastsShadows = true,
            ShadowPriority = 1
        };

        scene.Lights.Add(_sun);
        scene.Lights.Add(_bulb);
        scene.Lights.Add(_spot);

        // The light that comes from everywhere, low enough that each bay's own light is what shapes it.
        scene.Environment = new EnvironmentLight
        {
            SkyColor = new Vector3(0.060f, 0.070f, 0.095f),
            GroundColor = new Vector3(0.030f, 0.026f, 0.022f)
        };
    }

    public override Node BuildSubject()
    {
        var root = new Node { Name = "light types" };

        var plaster = Room.Plaster();
        var oak = Room.Oak();
        var stone = Room.Limestone();

        var walls = Projected(plaster, new Vector3(0.80f, 0.79f, 0.76f), UvSource.Triplanar, 0.6f, 1f);
        var floor = Projected(oak, new Vector3(0.85f), UvSource.PlanarY, 0.45f, 1f);
        var plinth = Projected(stone, new Vector3(0.90f), UvSource.Triplanar, 0.85f, 1f);
        var lintel = new Material { BaseColor = new Vector4(0.07f, 0.07f, 0.08f, 1f), Roughness = 0.8f };

        var width = BayWidth * 3f + Wall;
        var front = BayDepth / 2f;

        root.Children.Add(new MeshNode(Primitives.Box(width, 0.2f, BayDepth + Porch + 0.4f), floor)
        {
            Name = "floor",
            Position = new Vector3(0f, -0.1f, (Porch + 0.4f) / 2f)
        });

        root.Children.Add(new MeshNode(Primitives.Box(width, WallHeight, Wall), walls)
        {
            Name = "back wall",
            Position = new Vector3(0f, WallHeight / 2f, -front)
        });

        // The dividers reach as far forward as the roof. Shorter, and the sun crossing the open left bay
        // comes in under the roof in front of them, lighting a patch of the middle bay's floor whose edge
        // is the shadow of the roof's end, which the camera cannot see.
        for (var i = 0; i < 4; i++)
            root.Children.Add(new MeshNode(Primitives.Box(Wall, WallHeight, BayDepth + Porch), walls)
            {
                Name = $"divider {i}",
                Position = new Vector3((i - 1.5f) * BayWidth, WallHeight / 2f, Porch / 2f)
            });

        // A roof over the middle and right bays and not the left, reaching out past the front so a low sun
        // cannot slide in under it. This is the whole reason the sun lights one bay of three.
        root.Children.Add(new MeshNode(Primitives.Box(BayWidth * 2f + Wall, 0.16f, BayDepth + Porch), walls)
        {
            Name = "roof",
            Position = new Vector3(BayWidth / 2f, WallHeight + 0.08f, Porch / 2f)
        });

        // The lintel across the front, and on it what each bay is. It is a caption rather than part of the
        // building, so it casts nothing: the sun would lay its shadow across the front of the floor, well
        // away from the lintel and with nothing in the picture to say where it came from.
        root.Children.Add(new MeshNode(Primitives.Box(width, 0.66f, 0.12f), lintel)
        {
            Name = "lintel",
            Position = new Vector3(0f, WallHeight + 0.47f, front + Porch + 0.02f),
            CastsShadow = false
        });

        string[] names = ["Directional", "Point", "Spot"];
        string[] lines = ["direction, no position", "position, fades with distance", "position, direction and a cone"];

        for (var i = 0; i < 3; i++)
        {
            var x = (i - 1) * BayWidth;

            root.Children.Add(Label(names[i], 0.30f, new Vector3(x, WallHeight + 0.56f, front + 2.05f), new Vector3(0.95f)));
            root.Children.Add(Label(lines[i], 0.19f, new Vector3(x, WallHeight + 0.30f, front + 2.05f), new Vector3(0.62f, 0.64f, 0.68f)));

            root.Children.Add(new MeshNode(Primitives.Box(0.52f, PlinthHeight, 0.52f), plinth)
            {
                Name = $"plinth {i}",
                Position = new Vector3(x, PlinthHeight / 2f, PlinthZ)
            });

            var bust = Bust();
            bust.Position += new Vector3(x, PlinthHeight, PlinthZ);
            root.Children.Add(bust);

            // A glazed ball on the floor: its highlight says where the light is, and its shadow which way it falls.
            root.Children.Add(new MeshNode(Primitives.Sphere(0.24f, 40, 24), new Material
            {
                BaseColor = new Vector4(0.78f, 0.76f, 0.72f, 1f),
                Roughness = 0.28f
            })
            {
                Name = $"ball {i}",
                Position = new Vector3(x - 1.1f, 0.24f, 0.55f)
            });
        }

        // The sun's rays, parallel, falling through the open roof of the left bay.
        _rays = new LineNode
        {
            Positions = new Vector3[10],
            Color = new Vector3(1.00f, 0.86f, 0.55f),
            Opacity = 0.7f,
            Width = 2.2f
        };
        root.Children.Add(_rays);

        // The bulb: a cord, a cap and a lamp that shines. Unlit, because a light source with a dark side is
        // a contradiction.
        _bulbFixture = new Node { Name = "bulb" };
        //
        // Neither the lamps nor their fittings cast shadows. Both sit round the point the light comes from,
        // and a fitting that casts is a lampshade with no opening: it puts its own light out.
        _bulbFixture.Children.Add(new MeshNode(Primitives.Sphere(0.07f, 20, 12), new Material
        {
            BaseColor = new Vector4(1.00f, 0.86f, 0.62f, 1f),
            Unlit = true
        })
        {
            CastsShadow = false
        });
        _bulbFixture.Children.Add(new MeshNode(Primitives.Cylinder(0.035f, 0.05f, 0.08f, 12), lintel)
        {
            Position = new Vector3(0f, 0.09f, 0f),
            CastsShadow = false
        });
        root.Children.Add(_bulbFixture);

        _cord = new LineNode { Positions = new Vector3[2], Color = new Vector3(0.05f), Width = 1.5f };
        root.Children.Add(_cord);

        // Where the bulb's range sphere meets the floor.
        _reach = new LineNode
        {
            Positions = new Vector3[96],
            Color = new Vector3(1.00f, 0.74f, 0.44f),
            Opacity = 0.55f,
            Width = 1.5f
        };
        root.Children.Add(_reach);

        // The spot: a barrel on the ceiling, and its outer cone.
        _spotFixture = new Node { Name = "spot" };
        _spotFixture.Children.Add(new MeshNode(Primitives.Cylinder(0.11f, 0.15f, 0.30f, 20), new Material
        {
            BaseColor = new Vector4(0.10f, 0.10f, 0.11f, 1f),
            Metallic = 0.8f,
            Roughness = 0.4f
        })
        {
            // Pushed back up its own axis, so the lamp is at the barrel's mouth rather than inside it.
            Position = new Vector3(0f, 0.17f, 0f),
            CastsShadow = false
        });
        root.Children.Add(_spotFixture);

        _cone = new LineNode
        {
            Positions = new Vector3[48],
            Color = new Vector3(0.80f, 0.90f, 1.00f),
            Opacity = 0.35f,
            Width = 1.2f
        };
        root.Children.Add(_cone);

        Place(0f);
        return root;
    }

    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        Place((float)elapsed);
        camera.Yaw = MathF.Sin((float)elapsed * 0.17f) * 0.05f;
        scene.Invalidate();
    }

    /// <summary>Moves all three lights to where they are at <paramref name="t"/>, and their drawings with them.</summary>
    private void Place(float t)
    {
        if (_sun is not null)
        {
            _sun.Direction = SunDirection(t);
            _bulb.Position = BulbPosition(t);
            _spot.Direction = SpotDirection(t);
        }

        var sun = SunDirection(t);
        var bulb = BulbPosition(t);
        var spotAt = new Vector3(BayWidth, WallHeight - 0.25f, 0.55f);
        var spot = SpotDirection(t);

        // Five parallel rays, from just above the open roof of the left bay to just short of its floor.
        var rays = _rays.Positions;
        for (var i = 0; i < 5; i++)
        {
            var landing = new Vector3(-BayWidth + 0.2f + i * 0.42f, 0.02f, -1.2f + (i % 2) * 0.7f);
            var travel = (WallHeight + 0.25f - landing.Y) / -sun.Y;
            rays[i * 2] = landing - sun * travel;
            rays[i * 2 + 1] = landing - sun * 0.9f;
        }
        _rays.InvalidateGeometry();

        _bulbFixture.Position = bulb;
        _cord.Positions[0] = bulb + new Vector3(0f, 0.13f, 0f);
        _cord.Positions[1] = new Vector3(bulb.X, WallHeight, bulb.Z);
        _cord.InvalidateGeometry();

        var reach = MathF.Sqrt(MathF.Max(BulbRange * BulbRange - bulb.Y * bulb.Y, 0f));
        var ring = _reach.Positions;
        for (var i = 0; i < ring.Length / 2; i++)
        {
            ring[i * 2] = Circle(bulb, reach, i, ring.Length / 2);
            ring[i * 2 + 1] = Circle(bulb, reach, i + 1, ring.Length / 2);
        }
        _reach.InvalidateGeometry();

        _spotFixture.Position = spotAt;
        _spotFixture.Rotation = Aim(spot);

        // Twelve lines from the lamp to the outer cone's edge, three metres out, and the ring joining them.
        var cone = _cone.Positions;
        var axis = spot;
        var side = Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitZ));
        var up = Vector3.Cross(side, axis);
        var radius = MathF.Tan(25f * MathF.PI / 180f) * 3f;
        for (var i = 0; i < 12; i++)
        {
            var a = i / 12f * MathF.Tau;
            var b = (i + 1) / 12f * MathF.Tau;
            var edgeA = spotAt + axis * 3f + (side * MathF.Cos(a) + up * MathF.Sin(a)) * radius;
            var edgeB = spotAt + axis * 3f + (side * MathF.Cos(b) + up * MathF.Sin(b)) * radius;
            cone[i * 4] = spotAt;
            cone[i * 4 + 1] = edgeA;
            cone[i * 4 + 2] = edgeA;
            cone[i * 4 + 3] = edgeB;
        }
        _cone.InvalidateGeometry();
    }

    /// <summary>High, from the front and a little from the left, turning slowly so the parallel shadows turn together.</summary>
    private static Vector3 SunDirection(float t)
    {
        var turn = MathF.Sin(t * 0.35f) * 0.45f;
        return Vector3.Normalize(new Vector3(0.38f * MathF.Cos(turn) + 0.2f * MathF.Sin(turn), -0.88f, -0.30f));
    }

    /// <summary>
    /// Round the bust of the middle bay, at head height and a little above.
    ///
    /// Narrower across the bay than along it, so the bulb keeps clear of the side walls. A metre from the
    /// middle was barely a metre from a wall, bright enough to take the wall to white.
    /// </summary>
    private static Vector3 BulbPosition(float t) =>
        new(MathF.Cos(t * 0.6f) * 0.55f, BulbHeight, PlinthZ + 0.55f + MathF.Sin(t * 0.6f) * 0.75f);

    /// <summary>From the ceiling of the right bay, sweeping across the bust and back.</summary>
    private static Vector3 SpotDirection(float t)
    {
        var target = new Vector3(BayWidth + MathF.Sin(t * 0.5f) * 0.6f, PlinthHeight + 0.55f, PlinthZ);
        return Vector3.Normalize(target - new Vector3(BayWidth, WallHeight - 0.25f, 0.55f));
    }

    /// <summary>
    /// A point on the reach ring, held inside the middle bay. The ring is wider than the bay, and the bulb's
    /// light stops at the walls, so the part that would cross them runs along their foot instead of onto
    /// the next bay's floor.
    /// </summary>
    private static Vector3 Circle(Vector3 centre, float radius, int step, int steps)
    {
        var a = step / (float)steps * MathF.Tau;
        var side = (BayWidth - Wall) / 2f;

        return new Vector3(
            Math.Clamp(centre.X + MathF.Cos(a) * radius, -side, side),
            0.015f,
            MathF.Max(centre.Z + MathF.Sin(a) * radius, -(BayDepth - Wall) / 2f));
    }

    /// <summary>The rotation that turns a cylinder's axis, which is Y, to point along <paramref name="direction"/>.</summary>
    private static Quaternion Aim(Vector3 direction)
    {
        var from = -Vector3.UnitY;
        var axis = Vector3.Cross(from, direction);
        var dot = Vector3.Dot(from, direction);

        return axis.LengthSquared() < 1e-6f
            ? (dot > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI))
            : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(dot, -1f, 1f)));
    }

    private static LabelNode Label(string text, float height, Vector3 at, Vector3 colour) => new()
    {
        Text = text,
        Options = new TextOptions { Size = 96f },
        Height = height,
        Color = colour,
        Position = at
    };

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

    // ---- the bust ----

    private GltfModel? _bust;
    private float _bustScale = 1f;
    private Vector3 _bustOffset;

    /// <summary>
    /// One more copy of the scanned bust, standing on the origin at <see cref="BustHeight"/>. The file is read
    /// once per scene and its meshes and material are shared by all three copies; a sphere stands in if it
    /// cannot be read, so the bay still has something to light.
    /// </summary>
    private Node Bust()
    {
        _bust ??= LoadBust(out _bustScale, out _bustOffset);

        if (_bust is null)
            return new MeshNode(Primitives.Sphere(0.25f, 40, 24), new Material { BaseColor = new Vector4(0.8f, 0.8f, 0.8f, 1f) })
            {
                Position = new Vector3(0f, 0.25f, 0f)
            };

        var holder = new Node { Name = "bust", Scale = new Vector3(_bustScale), Position = _bustOffset };
        foreach (var child in _bust.Root.Children)
            holder.Children.Add(Copy(child));

        return holder;
    }

    private static GltfModel? LoadBust(out float scale, out Vector3 offset)
    {
        scale = 1f;
        offset = Vector3.Zero;

        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://Ava3D.Demo/Assets/bust.glb"));
            using var memory = new MemoryStream();
            stream.CopyTo(memory);

            var model = GltfLoader.LoadModel(memory.ToArray(), "bust");

            foreach (var node in Meshes(model.Root))
                if (node.Mesh is { } mesh)
                    node.Mesh = mesh.WithGeneratedTangents();

            if (model.Materials.All is [{ } marble, ..])
            {
                marble.OcclusionTexture = marble.MetallicRoughnessTexture;
                marble.Roughness = 0.9f;
            }

            var bounds = model.Root.Bounds;
            scale = BustHeight / MathF.Max(bounds.Size.Y, 0.001f);
            offset = new Vector3(-bounds.Center.X * scale, -bounds.Min.Y * scale, -bounds.Center.Z * scale);
            return model;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>A node and everything under it, sharing meshes and materials with the original.</summary>
    private static Node Copy(Node source)
    {
        Node copy = source is MeshNode { Mesh: { } mesh } meshNode
            ? new MeshNode(mesh, meshNode.Material)
            : new Node();

        copy.Name = source.Name;
        copy.Position = source.Position;
        copy.Rotation = source.Rotation;
        copy.Scale = source.Scale;

        foreach (var child in source.Children)
            copy.Children.Add(Copy(child));

        return copy;
    }

    private static IEnumerable<MeshNode> Meshes(Node root)
    {
        if (root is MeshNode mesh)
            yield return mesh;

        foreach (var child in root.Children)
        foreach (var found in Meshes(child))
            yield return found;
    }
}
