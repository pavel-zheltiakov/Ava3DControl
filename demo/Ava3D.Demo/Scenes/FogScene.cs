using System.Numerics;
using Avalonia.Media;
using Avalonia.Platform;
using Ava3D.Demo.Textures;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A spruce forest just after rain: a walk down a wet path while the mist lifts, and what is standing in it.
///
/// Fog is a property of distance, so the scene is built out of distance: rows of trunks one behind another
/// for sixty metres, and a hiker walking between them. With the mist thick, the third row is already gone.
/// As FogEnd moves out the forest comes back a row at a time — and so does a tyrannosaur coming down the
/// path, which is the same argument made by something a viewer cannot help watching: invisible at forty
/// metres, a silhouette at thirty, skin at ten.
///
/// The forest comes from <c>tools/models/build-forest.py</c> — one trunk, one crown, a fern, three rocks, a
/// log and a stump — placed here from a seed as instances, so a hundred trees are three draws. The bark, leaf
/// litter and moss are Poly Haven photographs (CC0, see Assets/CREDITS.md), projected rather than unwrapped.
/// The hiker and the animal are skinned glTF files from <c>tools/models/build-hiker.py</c> and
/// <c>build-tyrannosaur.py</c>.
/// </summary>
public sealed class FogScene : DemoScene
{
    private const float Cycle = 50f;

    /// <summary>
    /// The mist's colour as it appears on screen, and the background's. The fog itself is given this colour
    /// converted to linear — see <see cref="Stage"/> — which is what makes the far rows of trees disappear
    /// into the sky exactly.
    /// </summary>
    private static readonly Color Mist = Color.FromRgb(118, 130, 132);

    private static readonly Vector3 SunDirection = Vector3.Normalize(new Vector3(0.80f, -0.45f, 0.22f));

    private DirectionalLight _sun = null!;
    private EnvironmentLight _sky = null!;
    private readonly List<(SpriteNode Sprite, Vector3 Home, float Drift)> _wisps = [];
    private readonly List<(Material Material, MeshNode Node, Vector3 Foot)> _shafts = [];
    private string? _caption;

    private Figure? _hiker;
    private Figure? _rex;

    public override string Title => "Fog";

    public override string Summary => "A spruce forest after rain, the mist lifting, and what walks out of it";

    public override string Notes =>
        """
        Scene.FogColor, FogStart and FogEnd fade everything into one colour by its distance from the camera.
        Nothing nearer than FogStart is touched, anything past FogEnd is the fog colour exactly, and between
        them the mix is linear. They are scene properties rather than material ones, because fog is a fact
        about the air between the camera and a surface, not about the surface.

        The walk starts in thick mist, with FogEnd at 14 metres, so the forest is two rows deep. Then the
        mist lifts. FogEnd moves out to 60 metres and the rows come back one behind another, and something
        comes down the path out of them. Watch the animal rather than the trees: at forty metres it is the
        fog colour exactly, at thirty a silhouette, and at ten it has skin. Then the mist closes in again and
        takes it back the same way.

        FogColor is linear light, like every other colour on a scene. To make distant trees vanish into
        Scene.Background exactly, give the fog the background's colour converted to linear, each channel
        (byte / 255)^2.2. That is what this scene does. The bytes divided by 255 would leave every far tree
        a pale ghost against a darker sky. The scene renders with Scene.LinearHdr, so fog is mixed in as
        light, before bloom, exposure and the tone curve, and the background goes through the same curve:
        the match holds at any exposure, and a shaft of sun glows through the mist rather than lying on
        top of it. The default pipeline mixes fog after the tone map instead, and the same conversion
        matches there too.

        Fog applies to everything drawn: skinned figures, the light shafts, the drifting wisps of mist, and
        the sun's reflection in the puddles. The sun itself gets stronger as the mist lifts. That is
        DirectionalLight.Intensity rather than a fog setting, and it is there because it is what a morning
        after rain looks like.

        The hiker and the tyrannosaur are posed from this scene's clock rather than the view's, so any
        second of the walk is the same picture every time: each clip is a layer whose Time and Weight are
        written here, and Animator.Advance(0) applies them. A walk's playhead follows the distance covered
        rather than the time, which is what keeps a foot planted while its owner slows down.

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
        camera.FieldOfView = 52f;
        camera.NearPlane = 0.1f;
        camera.FarPlane = 140f;
        Film(camera, 0f);
    }

    public override void Stage(Scene scene)
    {
        // FogColor is linear light, like every colour on a scene. So the fog that matches a background is the
        // background's bytes decoded: bytes over 255 would come out lighter than the sky, and the far trees would
        // stand out against it as pale ghosts. Measured under the HDR pipeline below, sky and a fully fogged trunk
        // are the same pixel.
        scene.Background = Mist;
        scene.FogColor = new Vector3(Linear(Mist.R), Linear(Mist.G), Linear(Mist.B));
        scene.FogStart = 1.5f;
        scene.FogEnd = 14f;

        // Linear HDR, so fog is mixed into the picture as light, before bloom, exposure and the tone curve. A shaft
        // of sun then glows through the mist instead of lying on top of it, and the brightest things in the frame
        // roll off rather than clip. Exposure under one is the overcast: a forest after rain is a dim place.
        scene.LinearHdr = true;
        scene.Exposure = 0.65f;

        // No contact shading, and on purpose. At High it was half of the frame — nine and a half milliseconds of
        // twenty at 1080p on an M3 Max — and in this light, through this fog, a frame with it and a frame
        // without it are hard to tell apart. The mist already does what it would have done.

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
        var model = LoadModel("forest.glb");

        var bark = Photo("pine_bark", new Vector3(0.62f, 0.58f, 0.55f), 0.8f, UvSource.Triplanar, 1.3f);

        // Wet brown litter, and rough. Every surface on this floor used to be glossy enough to mirror the grey sky
        // at a grazing angle, and a sunlit patch of ground reflecting sky is what snow looks like.
        var litter = Photo("forest_leaves_04", new Vector3(0.27f, 0.22f, 0.17f), 0.95f, UvSource.PlanarY, 0.45f);
        var stone = Photo("mossy_rock", new Vector3(0.42f, 0.40f, 0.37f), 0.92f, UvSource.Triplanar, 0.9f);
        var moss = Photo("moss", new Vector3(0.8f, 0.78f, 0.72f), 0.95f, UvSource.Triplanar, 4.5f);

        // The needles are an image on cards; see build-forest.py for why, and for the core that casts the crown's
        // shadow in their place. Vertex colours darken the cards deep inside a crown.
        var needles = Foliage("spruce_needles", Vector3.One, 0.85f);
        var core = new Material { BaseColor = new Vector4(0.010f, 0.017f, 0.011f, 1f), Roughness = 0.95f };

        // Ferns, bilberry and grass carry their colour per vertex, so the material only has to be rough.
        var fronds = new Material { BaseColor = Vector4.One, Roughness = 0.78f };
        var leaves = new Material { BaseColor = Vector4.One, Roughness = 0.72f };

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
            BaseColor = new Vector4(0.030f, 0.028f, 0.024f, 0.6f),
            // Half there, and faded over most of its radius: at the camera's grazing angle even a rough puddle is a
            // mirror of the sky, and a mirror with an edge is a white slab lying on the path.
            Roughness = 0.12f,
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
            // Nothing stands where the animal walks. A trunk through a tyrannosaur is the one thing in this
            // picture nobody would read as fog.
            bool Clear(Vector3 at, float margin) => Rex.Distance(at) < margin;

            var trees = Scatter(random, 110, new Vector2(-26f, -80f), new Vector2(26f, 14f), 2.3f, clearing: 2.3f,
                at => Clear(at, 4.2f));

            // Every tree carries every crown, and the camera decides which one each tree wears: the full crown
            // within sixteen metres, the sparse one — the same outline from fewer, larger cards — beyond that,
            // and a lighter one still past thirty-five, where the fog has left nothing but the outline. See
            // Distant, which is also what stops a tree being drawn at all once the fog has swallowed it. No two
            // crowns quite the same green.
            MeshInstance Crown(Spot t) => Shaded(Place(t.At, t.Turn, t.Scale), t.At, 0.28f);
            var standing = trees.Select(t => Place(t.At, t.Turn, t.Scale)).ToList();

            root.Children.Add(Distant(model, Instanced(model, "Trunk", bark, standing), (25f, "Trunk.Far")));
            root.Children.Add(Distant(model, Instanced(model, "Crown", needles, trees.Select(Crown), shadow: false),
                (16f, "CrownFar"), (35f, "CrownFar.Distant")));
            root.Children.Add(Distant(model, Instanced(model, "CrownCore", core, standing),
                (16f, "CrownFarCore"), (35f, "CrownFarCore.Distant")));

            var ferns = Scatter(random, 90, new Vector2(-9f, -50f), new Vector2(9f, 10f), 0.9f, clearing: 1.3f, _ => false);
            for (var variant = 0; variant < 2; variant++)
            {
                var kind = variant;
                root.Children.Add(Distant(model, Instanced(model, $"Fern.{variant}", fronds,
                    ferns.Where((_, i) => i % 2 == kind).Select(f => Shaded(Place(f.At, f.Turn, 0.6f + f.Scale * 0.55f), f.At, 0.3f)),
                    shadow: false), 30f, (8f, $"Fern.{variant}.Far")));
            }

            for (var variant = 0; variant < 3; variant++)
            {
                var rocks = Scatter(random, 5, new Vector2(-12f, -45f), new Vector2(12f, 8f), 3f, clearing: 1.8f,
                    at => Clear(at, 2.5f));
                var placed = rocks.Select(r => Place(r.At, r.Turn, 0.35f + r.Scale * 0.8f)).ToList();
                root.Children.Add(Distant(model, Instanced(model, $"Rock.{variant}", stone, placed), (20f, $"Rock.{variant}.Far")));
                root.Children.Add(Distant(model, Instanced(model, $"RockMoss.{variant}", moss, placed, shadow: false),
                    (20f, $"RockMoss.{variant}.Far")));
            }

            MeshInstance[] log = [Place(new Vector3(-3.6f, 0f, -11f), 0.35f, 1f)];
            root.Children.Add(Distant(model, Instanced(model, "Log", bark, log)));
            root.Children.Add(Distant(model, Instanced(model, "LogMoss", moss, log, shadow: false)));
            root.Children.Add(Distant(model, Instanced(model, "Stump", bark, [Place(new Vector3(3.2f, 0f, -4.5f), 1.1f, 1f), Place(new Vector3(-4.4f, 0f, -24f), 2.4f, 1.2f)])));

            // The floor of a spruce wood: moss cushions, bilberry, a little grass along the path's edges and the
            // odd sapling. A seed of its own, so dressing the floor moves nothing else in the scene.
            var floor = new Random(71);

            for (var variant = 0; variant < 3; variant++)
            {
                var cushions = Scatter(floor, 16, new Vector2(-14f, -50f), new Vector2(14f, 12f), 1.4f, clearing: 1.0f, _ => false);
                root.Children.Add(Distant(model, Instanced(model, $"Moss.{variant}", moss,
                    cushions.Select(m => Shaded(Place(m.At, m.Turn, 0.6f + m.Scale * 0.6f), m.At, 0.25f)), shadow: false), 25f));
            }

            var bilberry = Scatter(floor, 170, new Vector2(-11f, -42f), new Vector2(11f, 12f), 0.55f, clearing: 1.25f,
                at => Clear(at, 2.2f));
            root.Children.Add(Distant(model, Instanced(model, "Bilberry", leaves,
                bilberry.Select(b => Shaded(Place(b.At, b.Turn, 0.8f + b.Scale * 0.8f), b.At, 0.3f)), shadow: false), 20f));

            var grass = Scatter(floor, 90, new Vector2(-6f, -35f), new Vector2(6f, 12f), 0.45f, clearing: 0.95f,
                at => Clear(at, 2.2f));
            root.Children.Add(Distant(model, Instanced(model, "Grass", leaves,
                grass.Select(g => Shaded(Place(g.At, g.Turn, 0.7f + g.Scale * 0.6f), g.At, 0.3f)), shadow: false), 16f));

            // Saplings are the far tree at about a tenth of its size: a metre or two of young spruce, trunk and all.
            var saplings = Scatter(floor, 14, new Vector2(-16f, -55f), new Vector2(16f, 10f), 3f, clearing: 2.6f,
                at => Clear(at, 4f) || trees.Any(t => Vector3.DistanceSquared(t.At, at) < 2.2f));
            MeshInstance Young(Spot t) => Place(t.At, t.Turn, 0.07f + t.Scale * 0.06f);
            root.Children.Add(Distant(model, Instanced(model, "Trunk", bark, saplings.Select(Young), label: "Sapling trunk"),
                30f, (12f, "Trunk.Far")));
            root.Children.Add(Distant(model, Instanced(model, "CrownFar", needles,
                saplings.Select(t => Shaded(Young(t), t.At, 0.25f)), shadow: false, label: "Sapling crown"), 30f, (15f, "Sapling crown.Far")));
            root.Children.Add(Distant(model, Instanced(model, "CrownFarCore", core, saplings.Select(Young), shadow: false, label: "Sapling core"), 30f));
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
            var foot = new Vector3(x, 0f, z);
            var beam = new MeshNode(Beam(0.9f + (float)random.NextDouble() * 1.2f, ShaftLength), material)
            {
                Name = $"shaft {i}",
                Position = foot,
                CastsShadow = false,
                IsPickable = false
            };
            _shafts.Add((material, beam, foot));
            root.Children.Add(beam);
        }

        // Wisps of low mist drifting between the trunks.
        //
        // Ground mist, not cloud: a streak with no edge anywhere. The cloud puff this used to borrow is lobed on
        // top and grey underneath, and sixteen of them in a row made one flat layer with a scalloped top.
        var mist = MistStreak();
        for (var i = 0; i < 18; i++)
        {
            var z = 4f - i * 3.1f;
            var home = new Vector3(((float)random.NextDouble() - 0.5f) * 24f, 0.3f + (float)random.NextDouble() * 1.9f, z);
            var wisp = new SpriteNode
            {
                Texture = mist,
                Position = home,
                Size = new Vector2(6f + (float)random.NextDouble() * 8f, 1.2f + (float)random.NextDouble() * 1.8f),
                Color = new Vector3(0.86f, 0.89f, 0.89f),
                Opacity = 0.2f,
                Blend = BlendMode.Alpha,
                DepthWrite = false,
                RenderOrder = 1
            };
            _wisps.Add((wisp, home, 0.15f + (float)random.NextDouble() * 0.25f));
            root.Children.Add(wisp);
        }

        // The cast. Either can be missing — a forest in a fog is still the demonstration — so both are optional.
        _hiker = Figure.Load("hiker.glb", "Walk", overlays: ["Idle", "StepBack"], gestures: ["LookUp"]);
        _rex = Figure.Load("tyrannosaur.glb", "Walk", overlays: ["Idle", "Roar"], gestures: []);

        if (_hiker is not null)
            root.Children.Add(_hiker.Holder);

        if (_rex is not null)
            root.Children.Add(_rex.Holder);

        return root;
    }

    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        var t = (float)(elapsed % Cycle);

        // Thick; lifting; clear; closing in again.
        var lift = Smooth((t - 8f) / 12f) * (1f - Smooth((t - 34f) / 8f));

        scene.FogEnd = 14f + lift * 46f;

        // Past FogEnd a surface is the fog's colour exactly, which is the background's — drawing it changes no
        // pixel. So nothing is drawn past it, and in the thick of the mist that is most of the forest.
#if !AVA3D_FROM_PACKAGE
        // Newer than the published package this file is also built against; there, the forest draws in full.
        foreach (var (node, farthest, reach) in _distant)
            node.MaxDrawDistance = MathF.Min(farthest, scene.FogEnd + reach);
#endif
        _sun.Intensity = 0.3f + lift * 0.9f;
        _sky.SkyColor = Vector3.Lerp(new Vector3(0.42f, 0.47f, 0.50f), new Vector3(0.55f, 0.58f, 0.58f), lift);


        foreach (var (sprite, home, drift) in _wisps)
        {
            sprite.Position = home + new Vector3(MathF.Sin((float)elapsed * 0.05f * drift * 6f) * 3f, 0f, 0f);
        }

        _caption = t switch
        {
            < 8f => "Just after rain. The mist ends the forest two rows in.",
            < 20f => "The mist lifts. As FogEnd moves out, the rows come back one behind another.",
            < 34f => "Grey at forty metres, a silhouette at thirty, skin at ten.",
            _ => "And it closes in again."
        };

        PoseHiker(t);
        PoseRex(t);
        Film(camera, t);

        // A shaft is a flat strip standing in for a volume. It is turned about its own axis to face the camera,
        // because a fixed plane seen along its length is a hard stripe across the picture; and it fades as the
        // camera nears it, because within a few metres of the lens it is a pane of light rather than light.
        var axis = -SunDirection;
        foreach (var (material, node, foot) in _shafts)
        {
            var toCamera = camera.Position - foot;
            var side = Vector3.Cross(axis, toCamera);
            if (side.LengthSquared() > 1e-6f)
            {
                side = Vector3.Normalize(side);
                var normal = Vector3.Cross(side, axis);
                node.Rotation = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                    side.X, side.Y, side.Z, 0f,
                    axis.X, axis.Y, axis.Z, 0f,
                    normal.X, normal.Y, normal.Z, 0f,
                    0f, 0f, 0f, 1f));
            }

            var near = Smooth((DistanceToSegment(camera.Position, foot, foot + axis * ShaftLength) - 3f) / 7f);
            material.BaseColor = material.BaseColor with { W = 0.14f * lift * near };
        }

        // The wisps likewise: a sheet of mist a metre from the lens is a grey card over the picture.
        foreach (var (sprite, _, _) in _wisps)
        {
            var near = Smooth((Vector3.Distance(Flat(sprite.Position), Flat(camera.Position)) - 3f) / 6f);
            sprite.Opacity = 0.2f * (1f - 0.7f * lift) * near;
        }

        scene.Invalidate();
    }

    // ---------------------------------------------------------------------------------------------------------
    // The walk. Every beat is a second of the cycle, and every position is a function of that second.
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>The hiker's pace, and where on the path he stops and starts again.</summary>
    private const float HikerSpeed = 1.25f, HikerStops = 14.5f, HikerGoes = 41f, HikerStart = 2f;

    /// <summary>When he steps back, and when he looks up at it.</summary>
    private const float StepBackAt = 27.4f, LookUpAt = 18.5f, LookDownAt = 36f;

    /// <summary>The animal's pace, where it stops on the path, when it roars, and when it leaves.</summary>
    private const float RexSpeed = 1.45f, RexEase = 2.2f, RexStops = 24.5f, RoarAt = 25.8f, RexLeaves = 31.5f;

    /// <summary>
    /// The path as a route, from behind the start to past the far edge of the forest. The hiker walks it in −Z.
    /// </summary>
    private static readonly Route Trail = new([.. Enumerable.Range(0, 60).Select(i => OnPath(16f - i * 2f))]);

    /// <summary>
    /// The animal's line: out of the trees on the left, down the path towards him, a wide turn to his right
    /// and away into the forest. It stops at the knot after the one where the path is joined — see
    /// <see cref="RexStops"/>, which the speed and the start are chosen to arrive at.
    /// </summary>
    private static readonly Route Rex = new(
    [
        new(-8f, 0f, -40f), OnPath(-31f), OnPath(-23f), OnPath(-15f),
        new(3.5f, 0f, -12f), new(8f, 0f, -18f), new(11f, 0f, -30f), new(13f, 0f, -45f), new(15f, 0f, -62f),
        new(15f, 0f, -85f)
    ]);

    /// <summary>The knot on the path where it stops, twelve metres short of him.</summary>
    private const int RexStopKnot = 3;

    /// <summary>When it sets off, worked back from where and when it has to stop.</summary>
    private static readonly float RexGoes = RexStops - RexEase - Rex.KnotDistance(RexStopKnot) / RexSpeed;

    private static Vector3 OnPath(float z) => new(PathX(z), 0f, z);

    private float HikerTravel(float t) =>
        Walked(t, -2f, HikerStops, HikerSpeed, 2f) - Walked(0f, -2f, HikerStops, HikerSpeed, 2f)
        + Walked(t, HikerGoes, 99f, HikerSpeed, 2f);

    private void PoseHiker(float t)
    {
        var s = HikerStart + HikerTravel(t);
        var at = Trail.At(s);
        var heading = Trail.Heading(s);

        // Watching it go: a quarter turn at most, while standing, towards where the animal is.
        var standing = Smooth((t - HikerStops + 2f) / 2f) * (1f - Smooth((t - HikerGoes) / 2f));
        var toward = Flat(RexAt(t) - at) is { } away && away.LengthSquared() > 1e-4f ? Vector3.Normalize(away) : heading;
        var watch = Smooth((t - RexLeaves) / 3f) * standing;
        heading = Vector3.Normalize(Vector3.Lerp(heading, toward, 0.45f * watch));

        if (_hiker is not { } figure)
            return;

        // The step back travels, and the holder takes the travel so the feet stay where the clip put them.
        var back = figure.Travel("StepBack", t - StepBackAt);
        figure.Place(at + Rotate(back, heading), heading);

        figure.Walk(s);
        figure.Overlay("Idle", t - HikerStops, standing);
        figure.Overlay("StepBack", t - StepBackAt, Window(t, StepBackAt, figure.Length("StepBack"), 0.2f, 0.7f));

        var look = figure.Length("LookUp");
        var hold = look * 0.45f;
        var lookTime = t < LookDownAt
            ? hold * Smooth((t - LookUpAt) / 1.4f)
            : hold + (look - hold) * Math.Clamp((t - LookDownAt) / 1.6f, 0f, 1f);
        figure.Gesture("LookUp", lookTime);

        figure.Apply();
    }

    private static float RexTravel(float t) =>
        Walked(t, RexGoes, RexStops, RexSpeed, RexEase) + Walked(t, RexLeaves, 99f, RexSpeed, RexEase);

    private static Vector3 RexAt(float t) => Rex.At(RexTravel(t));

    private void PoseRex(float t)
    {
        if (_rex is not { } figure)
            return;

        var s = RexTravel(t);
        figure.Place(Rex.At(s), Rex.Heading(s));

        var idle = (1f - Smooth((t - RexGoes) / 1.5f)) + Smooth((t - RexStops + RexEase) / RexEase) * (1f - Smooth((t - RexLeaves) / 1.5f));

        figure.Walk(s);
        figure.Overlay("Idle", t, idle);
        figure.Overlay("Roar", t - RoarAt, Window(t, RoarAt, figure.Length("Roar"), 0.35f, 0.5f));
        figure.Apply();
    }

    /// <summary>
    /// The camera: behind him on the path; down beside his shoulder when he stops, looking up the path at what
    /// is coming; round with him as it leaves; and behind him again as he walks on.
    /// </summary>
    private void Film(Camera camera, float t)
    {
        var s = HikerStart + HikerTravel(t);
        var hiker = Trail.At(s);
        var forward = Trail.Heading(s);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var bob = MathF.Sin(t * 5.4f) * 0.012f * (1f - Smooth((t - HikerStops + 2f) / 2f) + Smooth((t - HikerGoes) / 2f));

        // Following: three metres back, just off his right shoulder, over his head and down the path.
        var followEye = hiker - forward * 3.2f + right * 0.35f + new Vector3(0f, 1.78f + bob, 0f);
        var followLook = hiker + forward * 10f + new Vector3(0f, 1.35f, 0f);

        // Beside him: low, behind his right shoulder on the line to the animal, so he holds the left of the
        // frame and it holds the middle. The line turns as the animal walks, and the camera goes round with it.
        var rex = RexAt(t);
        var rexHead = rex + Rex.Heading(RexTravel(t)) * 4.8f + new Vector3(0f, 3.4f, 0f);
        var toward = Flat(rex - hiker) is { } line && line.LengthSquared() > 1f ? Vector3.Normalize(line) : forward;
        var side = Vector3.Normalize(Vector3.Cross(toward, Vector3.UnitY));
        // Further back and a little higher as it passes him on the way out, and aimed nearer him, so the two of
        // them still fit when it is nine metres off his shoulder rather than twelve in front of him.
        var passing = Smooth((t - RexLeaves) / 3f);
        var besideEye = hiker - toward * (2.7f + 1.6f * passing) + side * (1.1f + 0.2f * passing)
                        + new Vector3(0f, 1.35f + 0.35f * passing, 0f);
        var besideLook = Vector3.Lerp(hiker + new Vector3(0f, 1.5f, 0f), rexHead, 0.62f - 0.3f * passing);

        var beside = Smooth((t - 11f) / 6f) * (1f - Smooth((t - HikerGoes) / 5f));
        // Round him rather than through him: the two positions are blended as a direction and a distance from
        // where he stands, because a straight line between two points behind a man passes closer to his back
        // than either of them.
        var fromFollow = followEye - hiker;
        var fromBeside = besideEye - hiker;
        var around = Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(Flat(fromFollow)), Vector3.Normalize(Flat(fromBeside)), beside));
        var eye = hiker + around * float.Lerp(Flat(fromFollow).Length(), Flat(fromBeside).Length(), beside)
                  + new Vector3(0f, float.Lerp(fromFollow.Y, fromBeside.Y, beside), 0f);
        var look = Vector3.Lerp(followLook, besideLook, beside);

        // And a longer lens while it is standing off at a distance, opened again as it comes close enough to
        // need the width: twelve metres of animal at nine metres does not fit in thirty-eight degrees.
        var reach = Smooth((Vector3.Distance(Flat(rex), Flat(hiker)) - 9f) / 5f);
        camera.FieldOfView = 52f - 14f * reach * beside + 6f * passing * beside;

        // The roar arrives as a shiver in the camera rather than as a cut.
        var shake = Window(t, RoarAt + 0.8f, 2.4f, 0.3f, 0.8f) * 0.02f;
        eye += new Vector3(MathF.Sin(t * 37f), MathF.Sin(t * 29f + 1f), 0f) * shake;

        camera.LookFrom(eye, look);
    }

    /// <summary>
    /// Metres covered by a walk that sets off at <paramref name="go"/>, is up to speed <paramref name="ease"/>
    /// seconds later, and eases to a standstill at <paramref name="stop"/>. Smoothstep in speed, integrated.
    /// </summary>
    private static float Walked(float t, float go, float stop, float speed, float ease)
    {
        static float Up(float u) => u * u * u - u * u * u * u / 2f;

        if (t <= go)
            return 0f;

        var cruising = go + ease;
        var slowing = stop - ease;

        if (t < cruising)
            return speed * ease * Up((t - go) / ease);

        var covered = speed * ease * 0.5f;
        if (t < slowing)
            return covered + speed * (t - cruising);

        covered += speed * (slowing - cruising);
        if (t < stop)
        {
            var u = (t - slowing) / ease;
            return covered + speed * ease * (u - Up(u));
        }

        return covered + speed * ease * 0.5f;
    }

    /// <summary>1 while a one-shot of <paramref name="length"/> seconds is playing, with a fade at each end.</summary>
    private static float Window(float t, float start, float length, float fadeIn, float fadeOut) =>
        Smooth((t - start) / fadeIn) * (1f - Smooth((t - start - length) / fadeOut));

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };

    /// <summary>A figure-space offset (+Z forward) turned to face <paramref name="heading"/>.</summary>
    private static Vector3 Rotate(Vector3 offset, Vector3 heading) =>
        Vector3.Transform(offset, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(heading.X, heading.Z)));

    /// <summary>
    /// A rigged glTF figure, posed by hand: a holder that moves and turns, and one layer per clip with its time
    /// and weight written each frame.
    ///
    /// The view advances an animator on the compositor's clock, which is right for a character somebody is
    /// playing with and wrong for a walk that has to be the same picture at the same second every time. So
    /// neither animator is added to the scene. Each clip is played once, on a layer of its own, and from then on
    /// only its playhead and its weight change; <c>Animator.Advance(0)</c> applies them.
    /// </summary>
    private sealed class Figure
    {
        private readonly Animator _animator;
        private readonly Dictionary<string, AnimationLayer> _layers = new(StringComparer.OrdinalIgnoreCase);
        private readonly Node? _root;
        private readonly string _walk;
        private readonly float _stride;

        private Figure(string name, GltfModel model, string walk, string[] overlays, string[] gestures)
        {
            Holder = new Node { Name = name };
            foreach (var node in model.Root.Children.ToList())
                Holder.Children.Add(node);

            _animator = model.Animator;
            _root = Holder.Descendants.FirstOrDefault(n => string.Equals(n.Name, "root", StringComparison.OrdinalIgnoreCase));

            // The root's translation is travel, and the holder does the travelling.
            _animator.RootMotionNode = _root;
            _walk = walk;

            if (_animator.States.Contains(walk))
            {
                _animator.Play(walk).Loop = true;
                _layers[walk] = _animator.Base;
                _stride = Flat(Travel(walk, float.MaxValue)).Length();
            }

            foreach (var clip in overlays.Concat(gestures))
            {
                if (!_animator.States.Contains(clip))
                    continue;

                var layer = _animator.AddLayer(clip, model.Clips);
                layer.Blend = gestures.Contains(clip) ? AnimationBlend.Additive : AnimationBlend.Override;
                layer.Weight = 0f;
                layer.Play(clip).Loop = clip == "Idle";
                _layers[clip] = layer;
            }
        }

        public Node Holder { get; }

        public static Figure? Load(string file, string walk, string[] overlays, string[] gestures) =>
            LoadModel(file) is { Clips.Count: > 0 } model
                ? new Figure(Path.GetFileNameWithoutExtension(file), model, walk, overlays, gestures)
                : null;

        public float Length(string clip) => _animator.States.Find(clip)?.Clip.Duration ?? 0f;

        public void Place(Vector3 at, Vector3 heading)
        {
            Holder.Position = at;
            Holder.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(heading.X, heading.Z));
        }

        /// <summary>The walk's playhead from the distance walked: a stride of ground is one cycle of clip.</summary>
        public void Walk(float metres)
        {
            if (_stride > 0f && _layers.TryGetValue(_walk, out var layer))
                layer.States[_walk].Time = metres / _stride * Length(_walk) % Length(_walk);
        }

        /// <summary>An overriding clip at <paramref name="time"/>, blended over what is beneath by <paramref name="weight"/>.</summary>
        public void Overlay(string clip, float time, float weight)
        {
            if (!_layers.TryGetValue(clip, out var layer))
                return;

            var state = layer.States[clip];
            state.Time = state.Loop ? Wrap(time, state.Clip.Duration) : Hold(time, state.Clip.Duration);
            layer.Weight = weight;
        }

        /// <summary>An additive clip at <paramref name="time"/>, at full weight: its first frame adds nothing.</summary>
        public void Gesture(string clip, float time)
        {
            if (!_layers.TryGetValue(clip, out var layer))
                return;

            layer.States[clip].Time = Hold(time, layer.States[clip].Clip.Duration);
            layer.Weight = 1f;
        }

        /// <summary>How far a clip has carried its root by <paramref name="time"/>, in the figure's own axes.</summary>
        public Vector3 Travel(string clip, float time)
        {
            if (_root is null || _animator.States.Find(clip) is not { } state)
                return Vector3.Zero;

            var track = state.Clip.Tracks.FirstOrDefault(k => k.Target == _root && k.Path == AnimationPath.Translation);
            if (track is null)
                return Vector3.Zero;

            return track.SampleVector3(Math.Clamp(time, 0f, state.Clip.Duration)) - track.SampleVector3(0f);
        }

        public void Apply() => _animator.Advance(0);

        private static float Wrap(float time, float length) =>
            length > 0f ? time - MathF.Floor(time / length) * length : 0f;

        /// <summary>Clamped short of the end, so a one-shot never reports itself finished and leaves its layer.</summary>
        private static float Hold(float time, float length) => Math.Clamp(time, 0f, MathF.Max(0f, length - 0.001f));
    }

    /// <summary>
    /// A line through some knots, measured: Catmull-Rom between them, sampled densely, and walked by distance
    /// rather than by parameter — so a figure moving along it at a speed covers that many metres a second.
    /// </summary>
    private sealed class Route
    {
        private const int PerSpan = 24;

        private readonly Vector3[] _points;
        private readonly float[] _distance;

        public Route(IReadOnlyList<Vector3> knots)
        {
            var points = new List<Vector3>();

            for (var i = 0; i < knots.Count - 1; i++)
            {
                var p0 = knots[Math.Max(i - 1, 0)];
                var p1 = knots[i];
                var p2 = knots[i + 1];
                var p3 = knots[Math.Min(i + 2, knots.Count - 1)];

                for (var k = 0; k < PerSpan; k++)
                {
                    var u = k / (float)PerSpan;
                    points.Add(0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (u * u)
                                       + (3f * p1 - p0 - 3f * p2 + p3) * (u * u * u)));
                }
            }

            points.Add(knots[^1]);
            _points = [.. points];
            _distance = new float[_points.Length];

            for (var i = 1; i < _points.Length; i++)
                _distance[i] = _distance[i - 1] + Vector3.Distance(_points[i - 1], _points[i]);
        }

        /// <summary>How far along the line knot <paramref name="index"/> is.</summary>
        public float KnotDistance(int index) => _distance[Math.Min(index * PerSpan, _distance.Length - 1)];

        public Vector3 At(float metres)
        {
            metres = Math.Clamp(metres, 0f, _distance[^1]);
            var i = Array.BinarySearch(_distance, metres);
            if (i >= 0)
                return _points[i];

            i = ~i;
            var a = i - 1;
            var span = _distance[i] - _distance[a];
            return Vector3.Lerp(_points[a], _points[i], span > 0f ? (metres - _distance[a]) / span : 0f);
        }

        public Vector3 Heading(float metres)
        {
            var d = At(metres + 0.6f) - At(metres - 0.6f);
            return d.LengthSquared() > 1e-8f ? Vector3.Normalize(Flat(d)) : new Vector3(0f, 0f, -1f);
        }

        /// <summary>How far <paramref name="at"/> is from the nearest point of the line, on the ground.</summary>
        public float Distance(Vector3 at)
        {
            var best = float.MaxValue;
            for (var i = 0; i < _points.Length; i += 2)
                best = MathF.Min(best, Vector3.DistanceSquared(Flat(_points[i]), Flat(at)));

            return MathF.Sqrt(best);
        }
    }

    /// <summary>The path's line: a gentle meander down the middle of the forest.</summary>
    private static float PathX(float z) => 1.2f * MathF.Sin(z * 0.07f) + 0.5f * MathF.Sin(z * 0.19f + 1f);

    private readonly record struct Spot(Vector3 At, float Turn, float Scale);

    /// <summary>
    /// Up to <paramref name="count"/> places in an area, no two closer than <paramref name="spacing"/>, none
    /// within <paramref name="clearing"/> of the path, and none where <paramref name="blocked"/> says not.
    /// </summary>
    private static List<Spot> Scatter(
        Random random, int count, Vector2 min, Vector2 max, float spacing, float clearing, Func<Vector3, bool> blocked)
    {
        var spots = new List<Spot>();
        for (var attempt = 0; attempt < count * 40 && spots.Count < count; attempt++)
        {
            var x = min.X + (float)random.NextDouble() * (max.X - min.X);
            var z = min.Y + (float)random.NextDouble() * (max.Y - min.Y);

            if (MathF.Abs(x - PathX(z)) < clearing)
                continue;

            var at = new Vector3(x, 0f, z);
            if (blocked(at) || spots.Any(s => Vector3.DistanceSquared(s.At, at) < spacing * spacing))
                continue;

            spots.Add(new Spot(at, (float)random.NextDouble() * MathF.Tau, 0.8f + (float)random.NextDouble() * 0.45f));
        }

        return spots;
    }

    private static MeshInstance Place(Vector3 at, float turn, float scale) =>
        MeshInstance.At(at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn), scale);

    /// <summary>
    /// Gives a node its lighter meshes, a distance past which it is never drawn, and a place in the list
    /// <see cref="Update"/> walks to stop drawing it wherever the fog has already hidden it.
    ///
    /// The levels are the forest's own lighter meshes, by name, each taking over at its distance — see
    /// <c>MeshNode.LevelsOfDetail</c>. A level whose mesh is missing from the file is left out rather than
    /// failing, so an older forest.glb still draws.
    /// </summary>
    private Node Distant(GltfModel model, Node node, float farthest, params (float Distance, string Mesh)[] levels)
    {
        if (node is not MeshNode mesh)
            return node;

#if !AVA3D_FROM_PACKAGE
        foreach (var (distance, name) in levels)
            if (model.Root.Find<MeshNode>(name) is { Mesh: { } lighter })
                mesh.LevelsOfDetail.Add(new LevelOfDetail(distance, lighter));
#endif

        // How far past FogEnd a copy's centre can be while some of it is still nearer than FogEnd: its radius,
        // with room for the largest scale the scatter gives.
        var reach = mesh.Mesh!.Bounds.Radius * 1.3f;
        _distant.Add((mesh, farthest, reach));
        return mesh;
    }

    private Node Distant(GltfModel model, Node node, params (float Distance, string Mesh)[] levels) =>
        Distant(model, node, float.PositiveInfinity, levels);

    private readonly List<(MeshNode Node, float Farthest, float Reach)> _distant = [];

    private static Node Instanced(
        GltfModel model, string name, Material material, IEnumerable<MeshInstance> instances, bool shadow = true,
        string? label = null)
    {
        if (model.Root.Find<MeshNode>(name) is not { Mesh: { } mesh })
            return new Node { Name = label ?? name };

        return new MeshNode(mesh, material)
        {
            Name = label ?? name,
            Instances = [.. instances],
            CastsShadow = shadow
        };
    }

    /// <summary>
    /// A copy tinted a little lighter or darker than its neighbours, by where it stands rather than by a draw
    /// from the seed — so the tint is the same every build and no other placement moves because of it.
    /// </summary>
    private static MeshInstance Shaded(MeshInstance instance, Vector3 at, float spread)
    {
        var hash = MathF.Sin(at.X * 12.9898f + at.Z * 78.233f) * 43758.547f;
        var shade = 1f - spread * 0.5f + spread * (hash - MathF.Floor(hash));
        return instance with { Tint = new Vector4(shade, shade, shade, 1f) };
    }

    private static GltfModel? LoadModel(string file)
    {
        try
        {
            return GltfLoader.LoadModel(Read(file), Path.GetFileNameWithoutExtension(file));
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

    /// <summary>
    /// Needles on cards: the image's alpha cuts the card's outline, and both faces are lit, each as if it faced
    /// the viewer — so a branch seen from underneath shows its dark underside. See build-forest.py for why the
    /// cards do not carry the crown's normals instead.
    /// </summary>
    private static Material Foliage(string name, Vector3 tint, float roughness)
    {
        var material = new Material
        {
            BaseColor = new Vector4(tint, 1f),
            Roughness = roughness,
            AlphaCutoff = 0.42f,
            DoubleSided = true,
            Cull = CullMode.None
        };

        try
        {
            material.BaseColorTexture = Texture.FromEncoded(Read($"forest/{name}.png"), name);
        }
        catch
        {
            // Without its needles a card would draw as a solid green sheet, which is worse than no crown at all.
            material.BaseColor = new Vector4(tint, 0f);
        }

        return material;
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
            positions[1 + i] = edge * r * 0.35f;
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

    private const float ShaftLength = 20f;

    /// <summary>
    /// A long strip in its own space: across X, along Y from the ground up. Update turns it so that Y runs
    /// towards the sun and the face is towards the camera.
    /// </summary>
    private static Mesh Beam(float width, float length) => new()
    {
        Positions =
        [
            new Vector3(-width, 0f, 0f), new Vector3(width, 0f, 0f),
            new Vector3(width, length, 0f), new Vector3(-width, length, 0f)
        ],
        Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
        TexCoords = [new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)],
        Indices = [0, 1, 2, 0, 2, 3]
    };

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var u = Math.Clamp(Vector3.Dot(point - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector3.Distance(point, a + ab * u);
    }

    /// <summary>White, with its alpha soft across the width and faded at both ends, for the shafts.</summary>
    private static Texture MistStreak()
    {
        const int Width = 256, Height = 64;
        var pixels = new byte[Width * Height * 4];
        var random = new Random(41);
        var phases = Enumerable.Range(0, 8).Select(_ => (float)random.NextDouble() * MathF.Tau).ToArray();

        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var u = (x + 0.5f) / Width;
            var v = (y + 0.5f) / Height * 2f - 1f;

            // Thin at the ends and soft top and bottom, with a slow ragged density through it.
            var across = MathF.Exp(-v * v * 3.2f);
            var along = MathF.Pow(MathF.Sin(u * MathF.PI), 1.6f);
            var ragged = 0.62f + 0.18f * MathF.Sin(u * 9.4f + phases[0] + v * 1.7f) + 0.12f * MathF.Sin(u * 23f + phases[1] - v * 2.9f)
                         + 0.08f * MathF.Sin(u * 51f + phases[2] + v * 5.3f);

            var i = (y * Width + x) * 4;
            pixels[i] = pixels[i + 1] = pixels[i + 2] = 255;
            pixels[i + 3] = (byte)(255f * Math.Clamp(across * along * ragged, 0f, 1f));
        }

        return Texture.FromPixels(pixels, Width, Height, "mist", TextureWrap.ClampToEdge);
    }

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
