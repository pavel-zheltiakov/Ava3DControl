// Everything here is newer than the published package: Animator, AnimationLayer, AnimationMask,
// MorphShapes and GltfModel all arrived with the animation work and none of them exist in
// 12.1.0-preview.11. The public repository builds this same source against that package — see the long
// comment in Ava3D.Demo.Desktop.csproj — so without this guard the site's demo does not compile. It comes
// back on its own at the next release, when the package has the API.
#if !AVA3D_FROM_PACKAGE

using System.Numerics;
using Ava3D.Demo.Textures;
using Avalonia.Media;
using Avalonia.Platform;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A room with two rigged figures in it, each running through its own named animation states.
///
/// The scene next door builds its rig from primitives in C#, which is the right way to show what the API
/// looks like from the calling side. This is the other half of the same claim and it cannot be made by a
/// tube: that a skeleton somebody rigged in Blender — with actions somebody keyed, shape keys somebody
/// sculpted and eight influences on the vertices where a limb meets a body — arrives intact, and that a
/// state machine over it is four lines.
///
/// Three sizes of the same problem, on purpose. The tube is four joints and its answers can be checked on
/// paper. The mannequin is twenty and is the ordinary case. The theropod is twenty-four, has a five-joint
/// tail that has to follow through, legs that bend at three joints in alternating directions, and a jaw —
/// and it is the one that would show a blend accumulating its rotations wrongly.
///
/// <b>Why a room and not a backdrop.</b> Two of the things being shown cannot really be seen without one.
/// Root motion is a figure crossing a floor, and a floor is what says it crossed anything; a mask is a
/// gesture that leaves the legs alone, and legs walking somewhere is what makes that visible.
/// </summary>
public sealed class GalleryScene : DemoScene
{
    private GltfModel? _room;

    private readonly List<Showpiece> _exhibits = [];

    private string _detail = "";
    private int _slot = -1;
    private int _beat = -1;

    /// <summary>
    /// The top face of the turntable, in glTF's axes.
    ///
    /// Authored in Blender at (0, 0.45) with its top plate 0.337 m up, and the exporter sends (x, y, z)
    /// to (x, z, −y) — so a stage at +Y in the file is at −Z here.
    /// </summary>
    private static readonly Vector3 StageTop = new(0f, 0.337f, -0.45f);

    /// <summary>
    /// Everything Room.cs generates, made once for the life of the process.
    ///
    /// Build() runs again every time this scene is selected, and it used to call every generator again
    /// with it: about 2.6 Mtexel of noise fields, Voronoi cells and Skia encodes, on the UI thread, for
    /// images identical to the ones already in memory. Worse than the time it cost is what it did to the
    /// renderers — <see cref="Texture"/> is cached on the graphics card by instance identity, so a fresh
    /// set every rebuild is a fresh upload every rebuild, and the old ones stay resident until something
    /// trims them.
    ///
    /// Static because the generators are pure: same seeds, same numbers, same picture, every time.
    /// </summary>
    private static Dressing Made => _made ??= new Dressing();

    private static Dressing? _made;

    private sealed class Dressing
    {
        public Room.Surface Oak { get; } = Room.Oak();
        public Room.Surface Plaster { get; } = Room.Plaster();
        public Room.Surface Limestone { get; } = Room.Limestone();
        public Room.Surface Wool { get; } = Room.Wool();
        public Room.Surface Walnut { get; } = Room.Walnut();
        public Room.Surface Brushed { get; } = Room.Brushed();
        public Room.Surface Iron { get; } = Room.Iron();

        public Texture[] Artwork { get; } = [Room.Artwork(0), Room.Artwork(1), Room.Artwork(2)];

        public Texture Detail { get; } = Texture.DetailField(512, seed: 12);
        public Texture Environment { get; } = Room.Gallery();
    }

    /// <summary>Seconds each exhibit holds the stage before the next one takes it.</summary>
    private const double Dwell = 16.0;

    /// <summary>Seconds between animation states within a dwell. Four beats fill it exactly.</summary>
    private const double Beat = Dwell / 4.0;

    /// <summary>Degrees a second the turntable revolves. A full turn takes 22 seconds.</summary>
    private const float Revolve = 360f / 22f;

    public override string Title => "Gallery";

    public override string Summary => "Three models on a turntable: named states, layers, root motion declined";

    public override string Notes =>
        $"""
         Four .glb files, each loaded with one call. GltfLoader.LoadModel hands back a GltfModel — the
         node tree, the clips as named states, the blend shapes as parameters and the materials by name —
         and everything below is done through that and nothing else.

         {_detail}

         One exhibit at a time, revolving. Three models at three levels of effort, in the order that makes
         the comparison honest: a scanned marble with no rig at all, a robot generated from a script, and
         a sculpted theropod with a skeleton and six clips. The room is the same room for all three, and
         so is the light — which is the only way to see what the models are and not what they were lit by.

         The robot is the one a generator can do well, and that is why it is a robot. Hard surface means
         rigid parts: every piece of it is bound to exactly one bone at weight 1, because a forearm does
         not deform when an elbow bends, it swings — and what rigid binding costs is a gap at every joint,
         which is why there is a ball or a barrel on every axis. Nothing here is sculpted, and nothing
         here needed to be.

         The states are each file's own. Setting Animator.Default to the first of them is what makes the
         rest one-shots that blend back to it; there is no state machine to configure, and a clip cannot
         say which kind it is.

         Nothing travels, and that is a choice made in one line. Animator.RootMotionNode names the joint
         whose translation is distance rather than pose: naming it takes that translation out of the pose
         and reports it as Animator.RootMotion instead. So the theropod's walk — 2.43 m a stride, 1.24 m/s,
         measured off its own foot contacts — plays as an animal stepping on the spot, and the distance it
         would have covered is a number the caller may use or ignore. Add it to the node above the rig and
         the exhibit walks off the stage. Ignore it, as here, and it stays on the turntable.

         The gesture is a second layer. Animator.AddLayer runs Wave, or Roar, over whatever the base layer
         is doing, additively — so the arm waves and the jaw opens while the legs keep walking underneath.
         What a layer adds is the difference the clip makes, not the pose it holds.

         Every surface in the room is textured, and none of the textures are in the file. The .glb carries
         sixteen materials that are a colour and a roughness each; Room.cs generates the oak, plaster,
         limestone, wool, walnut, brushed steel and three paintings at load, and GalleryScene.Dress puts
         them on by name. Baking them in would have added about two and a half megabytes of PNG to a 300 KB
         asset for surfaces that are arithmetic.

         They are projected rather than unwrapped. This room is sixty boxes and cylinders swept out of a
         script and there is no unwrap in it worth painting into, so each material sets UvSource and a
         UvDensity in repeats per metre — the same number on a 6 m floor and a 62 mm spotlight barrel — and
         the texel density comes out right without arithmetic at any call site. The paintings and the scan
         are the exceptions and have to be: a picture has a top and a frame to fill exactly, and a scan's
         maps were baked for its own unwrap.

         Under all of it is one detail field, shared by the whole scene at a fifth of a millimetre a
         repeat, with each material saying how much of it to take. It is what carries the canvas tooth on
         the paintings, the weave in the mannequin's suit and the pores in the theropod's hide — none of
         which any map here is fine enough to hold.

         The lighting is a gallery's rather than a room's: seven spots on two modelled tracks, one keying
         and filling the turntable and washing the pictures from two metres out, plus the glowing seam
         under the stage's lip, which is a point light as well as an emissive surface. The tracks and their
         targets are a table in build-gallery.py, and the same numbers turned into glTF's axes are the
         lights here.
         """;

    public override SceneLook Look => SceneLook.Studio;

    public override bool Animates => true;

    public override bool DrivesCamera => true;

    /// <summary>
    /// The camera is set here and AutoFit stays out of it.
    ///
    /// Not a preference. AutoFit frames the scene's bounding sphere, and this scene's bounds change every
    /// frame because two figures are walking across it — so the room breathes in and out of the shot as
    /// they move, which reads as a camera fault and is really a camera doing exactly what it was asked.
    /// </summary>
    public override bool FramesItself => true;

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(40);

    /// <summary>
    /// A gallery, lit the way a gallery is: dark walls, and three pools from the track overhead.
    ///
    /// The room's own fittings are modelled but carry no lights — glTF can express them and the file
    /// deliberately does not, because the demo's lighting belongs where it can be adjusted against what
    /// the renderer actually does. What the fittings are for is the other half of the same problem: a
    /// scene lit from above with nothing overhead reads as lit by nothing.
    /// </summary>
    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(10, 11, 14);

        // The room lights itself as well as being lit. An analytic hemisphere puts its brightest value at
        // the zenith and grades smoothly down, so every metal surface under it is one vertical ramp —
        // correct, and characterless. An image of this room puts three warm pools overhead and leaves the
        // walls dim, which is what the bench legs and the spotlight barrels actually reflect.
        scene.Environment = new EnvironmentLight
        {
            Texture = Made.Environment,
            Intensity = 0.82f
        };

        // One field of noise for every material in the scene, at a fifth of a millimetre a repeat. It is
        // what carries the surface below the size a tiling map can afford to hold — see Dress, where each
        // material says how much of it to take, and the Detail layer scene, which is about nothing else.
        scene.Detail.Texture = Made.Detail;
        scene.Detail.Density = 180f;

        // A gallery is a dark room with bright fittings in it, which is the case the last three of these
        // exist for: the exposure to place the mid-tones, the bloom so a lens reads as lit rather than as
        // a bright patch painted on, and the vignette to hold the eye off the corners.
        scene.Exposure = 0.95f;
        scene.BloomThreshold = 0.86f;
        scene.BloomIntensity = 0.32f;
        scene.BloomRadius = 20f;
        scene.Vignette = 0.30f;

        // A scene arrives with a directional light already in it — the one Scene.Light names — and it is
        // at full strength. Leaving it there and adding spots on top is how this scene first came out as
        // a uniformly white box with no pools in it at all: the sun was doing all the work and the
        // fittings overhead were decoration. Re-aimed here as the cool fill from the open side rather
        // than replaced, because a fourth light would leave the third one still shining. Kept low, because
        // everything below is a pool and a fill bright enough to see is a fill that fills them in.
        scene.Light.Direction = Vector3.Normalize(new Vector3(0.25f, -0.35f, -1f));
        scene.Light.Color = new Vector3(0.55f, 0.62f, 0.80f);
        scene.Light.Intensity = 0.16f;
        scene.Light.Ambient = 0.02f;

        // The exhibit key is 8 and not the 26 it started at, and the difference is a lesson worth
        // keeping. A spot two metres from a subject at 26 puts more than one unit of light on anything
        // facing it, so every lit face clips to white after the tone curve — and what that looks like is
        // a material fault. It cost an afternoon of taking base colours down: the turntable's top went
        // from 0.64 to 0.38 and the robot's iron to 0.34, each time making the shadowed side darker and
        // the lit side no less white, which is exactly the signature of compensating a light with a
        // material. The light was always the thing that was wrong.
        //
        // Seven spots, on the two tracks the room models — the front one throwing the pools people stand
        // in, the back one washing the pictures from a metre out, which is where a picture track goes and
        // is why a painting in a real gallery is brighter than the wall it hangs on.
        //
        // The picture track stands two metres out from the wall, and both reasons are the same geometry.
        // A head close to a wall lights the top of it from a third of the distance it lights the bottom,
        // and inverse-square does the rest: the hot spot lands above the frame however carefully the thing
        // is aimed. And a cone meeting a plane more steeply than its own half-angle intersects it in a
        // hyperbola, which on a wall is an arch with a hard top edge — three of those is what the first
        // version of this drew, and widening the cone is the cause rather than the cure. From two metres
        // back the throw is nearly square to the wall, the intersection closes into an ellipse, and a
        // picture gets a pool the shape of a pool.
        //
        // Positions and targets are TRACKS in build-gallery.py, turned into glTF's axes: the exporter
        // sends Blender's (x, y, z) to (x, z, -y), so a fitting authored a metre in front of the back wall
        // at y = 1.4 is at z = -1.4 here. Aimed by naming what each one is pointing at rather than by a
        // direction vector, because a direction vector is the thing that silently stops agreeing with the
        // fitting the geometry drew.
        (Vector3 At, Vector3 Sees, float Power, float Warm, float Inner, float Outer, bool Shadows)[] spots =
        [
            (new(-1.55f, 2.9f, 0.9f), new(-0.30f, 1.20f, -0.45f), 8f, 1.00f, 15f, 32f, true),
            (new(0.55f, 2.9f, 0.9f), new(0.28f, 0.70f, -0.45f), 5.5f, 0.94f, 16f, 36f, false),
            (new(1.45f, 2.9f, 0.9f), new(0.10f, 0.02f, 1.70f), 20f, 0.95f, 16f, 34f, false),
            (new(2.15f, 2.9f, 0.9f), new(2.30f, 0.50f, -0.10f), 18f, 0.93f, 15f, 32f, false),

            (new(-1.85f, 2.9f, -0.35f), new(-1.85f, 1.78f, -2.44f), 6f, 1.00f, 16f, 30f, false),
            (new(0f, 2.9f, -0.35f), new(0f, 1.78f, -2.44f), 6f, 0.98f, 16f, 30f, false),
            (new(1.85f, 2.9f, -0.35f), new(1.85f, 1.78f, -2.44f), 6f, 0.95f, 16f, 30f, false)
        ];

        foreach (var (at, sees, power, warm, inner, outer, shadows) in spots)
            scene.Lights.Add(new SpotLight
            {
                Position = at,
                Direction = Vector3.Normalize(sees - at),
                Color = new Vector3(1.0f, 0.95f * warm, 0.86f * warm),
                Intensity = power,
                Range = 10f,
                InnerConeDegrees = inner,
                OuterConeDegrees = outer,
                CastsShadows = shadows
            });

        // The seam under the turntable's lip, as a light rather than only as a glow. A projector base
        // that shines is the whole of the hologram staging: it throws cool light up the underside of
        // whatever is standing on it, which no overhead spot can do and which is the one lighting cue that
        // says "this thing is being displayed" rather than "this thing is in a room".
        //
        // A point light rather than a spot, because a ring emits in every direction and there is no cone
        // to describe. Its range is short on purpose: it should reach the exhibit and nothing else.
        scene.Lights.Add(new PointLight
        {
            Position = new Vector3(0f, 0.42f, -0.45f),
            Color = new Vector3(0.42f, 0.72f, 1.00f),
            Intensity = 2.6f,
            Range = 2.6f
        });

        scene.ShadowMapSize = 2048;
    }

    public override void Frame(Camera camera)
    {
        camera.Target = new Vector3(0.02f, 1.02f, -0.45f);
        camera.Distance = 3.75f;
        camera.Yaw = 0.20f;
        camera.Pitch = 0.10f;
    }

    public override Scene Build()
    {
        var scene = new Scene();
        Stage(scene);

        _room = LoadModel("gallery.glb", out var roomBytes);
        if (_room is not null)
        {
            Dress(_room);
            scene.Children.Add(Wrap(_room, "gallery"));
        }

        var bust = LoadModel("bust.glb", out var bustBytes);
        var robot = LoadModel("robot.glb", out var robotBytes);
        var rex = LoadModel("trex.glb", out var rexBytes);

        // Three levels of effort, shown one at a time. The order is deliberate: the scan first, so the
        // eye has the reference before the two rigs it is being asked to compare against.
        //
        // The robot is generated, and it is the one of the three that a generator can do well. A body is
        // an organic surface and a script cannot author one; a machine is rigid parts, bevelled edges and
        // exposed joints, which is arithmetic. The figure that used to stand here was a mannequin grown
        // along its own skeleton, and next to a photogrammetry scan it looked like exactly that.
        if (bust is not null)
            Exhibit(scene, Scanned(bust), 2.2f, "bust", []);

        if (robot is not null)
            Exhibit(scene, robot, 1.0f, "robot", ["Idle", "Walk", "Wave", "LookAround"], gesture: 2);

        if (rex is not null)
            Exhibit(scene, rex, 0.21f, "rex", ["Idle", "Walk", "Roar", "Run"], gesture: 2);

        _detail =
            $"{(roomBytes + bustBytes + robotBytes + rexBytes) / 1024:N0} KB of .glb across four files. " +
            $"The robot is {Joints(robot)} joints and {Clips(robot)} clips, the theropod " +
            $"{Joints(rex)} and {Clips(rex)}; the marble is {Tris(bust):N0} triangles and no rig at all.";

        return scene;
    }

    /// <summary>
    /// The bust on the plinth: somebody's scan, dropped in and lit by this room.
    ///
    /// <b>Why there is a downloaded asset in a demo that generates everything else.</b> The two figures
    /// are grown along their own skeletons by Blender's Skin modifier, which is the right way to build
    /// something that has to agree with a rig and the wrong way to make anything look sculpted — there
    /// are no folds in a body that has no surface. A gallery is exactly the room in which to say so: this
    /// is 17,456 triangles of photogrammetry with 2K diffuse, normal and ARM maps beside a mannequin made
    /// of twenty capsules, and the difference between them is the honest one.
    ///
    /// CC0, from Poly Haven, and repacked into a single .glb by tools/packglb — see Assets/CREDITS.md,
    /// which carries the same note for the camera in the model scene.
    ///
    /// <b>Tangents are generated here.</b> The file carries positions, normals and UVs and no TANGENT, as
    /// most scans do, and a normal map read on the mesh's own coordinates needs a tangent frame — the
    /// projected sources build one from the projection, and this material cannot use a projection because
    /// its map was painted for its own unwrap. One call, at load, and the folds light correctly.
    /// </summary>
    private static GltfModel Scanned(GltfModel model)
    {
        foreach (var node in Meshes(model.Root))
            if (node.Mesh is { } mesh)
                node.Mesh = mesh.WithGeneratedTangents();

        if (model.Materials.All is [{ } marble, ..])
        {
            // The one occlusion map in this scene that is read with the coordinates it was baked for.
            // Everything in the room is projected and cannot use one — see Dress — but this material is
            // on the mesh's own UVs, so glTF's ARM packing works as intended and the folds under the chin
            // get the shadow the scan recorded.
            marble.OcclusionTexture = marble.MetallicRoughnessTexture;

            marble.Roughness = 0.92f;
            marble.DetailScale = 700f;
            marble.DetailNormal = 0.22f;
            marble.DetailRough = 0.18f;
            marble.DetailTint = 0.06f;
        }

        return model;
    }

    /// <summary>
    /// One exhibit, on the turntable, hidden until its turn.
    ///
    /// <b>The holder is what revolves</b>, and it has to be a node above the rig rather than the rig
    /// itself: a skinned mesh sits where its joints put it and its own transform does nothing, so turning
    /// a character means turning something its skeleton hangs from.
    ///
    /// <b>Root motion is read and thrown away, and that is the feature.</b> Setting
    /// <c>Animator.RootMotionNode</c> takes the root joint's translation <i>out</i> of the pose and
    /// reports it as <c>Animator.RootMotion</c> instead — so a clip that travels 2.4 m a stride plays as
    /// a figure stepping on the spot, and the distance it would have covered is a number the caller may
    /// use or ignore. This one ignores it, which is what makes a walk cycle work on a turntable. Hand the
    /// same number to the holder's position and the exhibit walks off the stage; that is the whole of the
    /// difference between the two, and it is one line either way.
    /// </summary>
    private void Exhibit(
        Scene scene, GltfModel model, float scale, string name, string[] beats, int gesture = -1)
    {
        var holder = new Node
        {
            Name = name,
            Position = StageTop,
            Scale = new Vector3(scale),
            IsVisible = false
        };

        foreach (var root in model.Root.Children.ToList())
            holder.Children.Add(root);

        scene.Children.Add(holder);
        Figure(model);

        if (model.Clips.Count > 0)
        {
            // The loader registered this animator in the scene it built. That is a different scene, so it
            // is registered here — once, because a second registration runs every clip at double speed.
            scene.Animators.Add(model.Animator);
            model.Animator.Default = beats.Length > 0 ? beats[0] : null;

            if (Find(model.Root, "root") is { } joint)
                model.Animator.RootMotionNode = joint;
        }

        _exhibits.Add(new Showpiece
        {
            Name = name,
            Holder = holder,
            Model = model,
            Beats = beats,
            GestureBeat = gesture
        });
    }

    /// <summary>What is on the stage, and what it does while it is there.</summary>
    private sealed class Showpiece
    {
        public required string Name { get; init; }

        public required Node Holder { get; init; }

        public required GltfModel Model { get; init; }

        /// <summary>The clip to play on each of the four beats. Empty for something with no rig.</summary>
        public required string[] Beats { get; init; }

        /// <summary>Which beat runs its clip on an additive layer instead of the base one, or -1.</summary>
        public required int GestureBeat { get; init; }

        public AnimationLayer? Layer { get; set; }
    }

    private static IEnumerable<MeshNode> Meshes(Node root)
    {
        if (root is MeshNode mesh)
            yield return mesh;

        foreach (var child in root.Children)
        foreach (var found in Meshes(child))
            yield return found;
    }

    /// <summary>
    /// Every surface in the room, given the maps it should have had in the first place.
    ///
    /// <b>Why none of this is in the .glb.</b> The file carries sixteen materials that are a colour and a
    /// roughness each, and it stays that way on purpose. Baking these maps into it would put about two and
    /// a half megabytes of PNG into a 300 KB asset for surfaces that are arithmetic; generating them here
    /// costs a few milliseconds once, adds nothing to the download, and leaves the numbers legible — the
    /// oak's grain is a noise field with a low frequency along the board and a high one across it, and you
    /// can read that in Room.cs rather than infer it from an image.
    ///
    /// <b>Why every one of them is projected.</b> This room is sixty boxes and cylinders swept out of a
    /// Blender script; there is no unwrap in it worth painting into, and there is no reason there should
    /// be. Under a projection the density is <see cref="Material.UvDensity"/> in repeats per metre, and it
    /// is the same number whatever the surface is — so a 6 m floor at 0.45 and a 62 mm spotlight barrel at
    /// 4 both come out at the texel density they were drawn for, with no arithmetic at either call site.
    /// The paintings are the exception and have to be: a picture has a top and a frame to fill exactly,
    /// which is the one thing a projection cannot say.
    ///
    /// <b>And why no occlusion maps.</b> Every backend samples the occlusion map with the mesh's own
    /// texture coordinates while the other three go through the projection, so an occlusion map here would
    /// be read with coordinates nothing else in the material is using. What these surfaces want occluded
    /// is their joints and their weave, and that is multiplied into the base colour in Room.cs instead.
    /// </summary>
    private static void Dress(GltfModel room)
    {
        var plaster = Made.Plaster;
        var stone = Made.Limestone;
        var steel = Made.Brushed;

        // Floor and ceiling face one way each, so they take a planar source and one sample per map. The
        // walls do not — one material is on three walls facing two different axes — and neither does
        // anything with a curve or an edge on it, so those get the triplanar source and pay for three.
        Wear(room, "Floor", Made.Oak, UvSource.PlanarY, 0.45f,
            tint: new Vector3(0.80f, 0.79f, 0.77f), detail: 0.30f, detailScale: 70f);

        Wear(room, "Ceiling", plaster, UvSource.PlanarY, 0.70f,
            tint: new Vector3(0.38f, 0.38f, 0.40f), detail: 0.16f, detailScale: 120f);

        Wear(room, "Wall", plaster, UvSource.Triplanar, 0.60f,
            tint: new Vector3(0.47f, 0.46f, 0.45f), detail: 0.22f, detailScale: 110f);

        // The joinery is the same plaster read forty times smaller and finished glossier, which is what
        // eggshell paint on timber is. A separate map for it would be a separate map of the same thing.
        Wear(room, "Trim", plaster, UvSource.Triplanar, 3.0f,
            tint: new Vector3(0.64f, 0.63f, 0.60f), roughness: 0.52f, detail: 0.18f, detailScale: 320f);

        Wear(room, "Frame", Made.Walnut, UvSource.Triplanar, 6.0f,
            tint: new Vector3(0.62f, 0.58f, 0.55f), roughness: 0.78f, detail: 0.24f, detailScale: 620f);

        Wear(room, "Mount", plaster, UvSource.Triplanar, 4.0f,
            tint: new Vector3(0.84f, 0.82f, 0.78f), roughness: 0.95f, detail: 0.35f, detailScale: 520f);

        Wear(room, "Plinth", stone, UvSource.Triplanar, 0.85f,
            tint: new Vector3(0.60f, 0.60f, 0.62f), detail: 0.26f, detailScale: 130f);

        Wear(room, "PlinthTop", stone, UvSource.Triplanar, 0.85f,
            tint: new Vector3(0.60f, 0.60f, 0.62f), roughness: 0.82f, detail: 0.22f, detailScale: 130f);

        Wear(room, "Rug", Made.Wool, UvSource.PlanarY, 1.5f,
            tint: new Vector3(0.40f, 0.38f, 0.37f), detail: 0.30f, detailScale: 220f);

        Wear(room, "Timber", Made.Walnut, UvSource.PlanarY, 1.0f, detail: 0.20f, detailScale: 150f);

        Wear(room, "Metal", steel, UvSource.Triplanar, 4.0f, metallic: 1f, detail: 0.30f, detailScale: 280f);

        // The two surfaces in the room that are light rather than lit: the spotlight lenses, and the seam
        // under the turntable's lip. Both are pushed over one so they clear the bloom threshold after the
        // tone curve has compressed them — see Stage.
        if (room.Materials.Find("Lens") is { } lens)
        {
            lens.EmissiveColor = new Vector3(2.40f, 2.15f, 1.75f);
            lens.BaseColor = new Vector4(0.92f, 0.90f, 0.84f, 1f);
            lens.Roughness = 0.14f;
        }

        if (room.Materials.Find("Ring") is { } ring)
        {
            ring.EmissiveColor = new Vector3(0.55f, 1.35f, 2.30f);
            ring.BaseColor = new Vector4(0.30f, 0.45f, 0.60f, 1f);
            ring.Roughness = 0.22f;
        }

        // The three paintings, on the mesh's own coordinates. The canvas tooth under them is the scene's
        // detail layer at a much finer density than anything else in the room takes it at, which is the
        // cheapest way to have a weave: no map, no unwrap, one field already in memory.
        for (var i = 0; i < 3; i++)
        {
            if (room.Materials.Find($"Panel{(char)('A' + i)}") is not { } art)
                continue;

            art.BaseColorTexture = Made.Artwork[i];
            art.BaseColor = Vector4.One;
            art.Roughness = 0.66f;
            art.Metallic = 0f;
            art.UvSource = UvSource.Mesh;

            art.DetailScale = 620f;
            art.DetailNormal = 0.35f;
            art.DetailRough = 0.22f;
            art.DetailTint = 0.08f;
        }
    }

    /// <summary>One material, wearing one generated surface.</summary>
    /// <param name="density">Repeats per metre. The same number means the same thing on every surface.</param>
    /// <param name="tint">
    /// Multiplied into the base-colour map. It is how one plaster is a wall, a ceiling and a skirting
    /// board, and it is why the maps in Room.cs are held near white.
    /// </param>
    /// <param name="roughness">
    /// Multiplied into the map's own roughness, so this can only make a surface smoother. That is the same
    /// relationship glTF gives the factor and the map, and it is the right way round: the map says what
    /// the material is, and the factor says how it was finished.
    /// </param>
    /// <param name="detail">How much of the scene's detail field this surface takes.</param>
    private static void Wear(
        GltfModel model, string name, Room.Surface surface,
        UvSource source, float density,
        Vector3? tint = null, float roughness = 1f, float metallic = 0f,
        float detail = 0.25f, float detailScale = 90f)
    {
        if (model.Materials.Find(name) is not { } material)
            return;

        material.BaseColorTexture = surface.BaseColor;
        material.MetallicRoughnessTexture = surface.MetallicRoughness;
        material.NormalTexture = surface.Normal;

        material.BaseColor = new Vector4(tint ?? Vector3.One, 1f);
        material.Roughness = roughness;
        material.Metallic = metallic;

        material.UvSource = source;

        // World space, and only because this room never moves. Two identical walls at two positions then
        // read different parts of the same map, which breaks up a repeat for nothing — and is exactly the
        // wrong choice for an exhibit that revolves, whose object space is the one that turns with it.
        material.UvSpace = MappingSpace.World;
        material.UvDensity = density;
        material.UvSharpness = 6f;

        material.DetailScale = detailScale;
        material.DetailNormal = detail;
        material.DetailRough = detail * 0.7f;
        material.DetailTint = detail * 0.4f;
    }

    /// <summary>
    /// One of the robot's materials, wearing the worn-iron surface at its own scale.
    ///
    /// Object space, not world. Everything in the room is projected in world space because the room does
    /// not move and two identical walls then read different parts of the map for nothing — but an exhibit
    /// on a turntable moves continuously, and a world-space field on it is a texture the model slides
    /// through as it revolves.
    /// </summary>
    private static void Metal(GltfModel model, string name, float density)
    {
        if (model.Materials.Find(name) is not { } material)
            return;

        var iron = Made.Iron;

        material.BaseColorTexture = iron.BaseColor;
        material.MetallicRoughnessTexture = iron.MetallicRoughness;
        material.NormalTexture = iron.Normal;

        material.UvSource = UvSource.Triplanar;
        material.UvSpace = MappingSpace.Object;
        material.UvDensity = density;
        material.UvSharpness = 5f;

        material.DetailScale = density * 90f;
        material.DetailNormal = 0.22f;
        material.DetailRough = 0.20f;
        material.DetailTint = 0.08f;
    }

    /// <summary>
    /// An exhibit's own materials, given the fine end of their surfaces.
    ///
    /// Neither rig has a base map fine enough for the distance this camera stands at — the mannequin has
    /// five flat colours and the theropod a 1K hide over a twelve-metre animal — and that is the
    /// difference between a character and a toy. It costs one field, already generated for the room, and
    /// three numbers per material.
    ///
    /// Object space rather than world, which for these is not a preference: a world-space field on
    /// something that revolves swims across it as it turns.
    ///
    /// The names are looked for and missed silently, which is what lets one table serve three models that
    /// were built by three different people.
    /// </summary>
    private static void Figure(GltfModel model)
    {
        // The robot is bare iron, and one generated surface serves all four of its tempers: scratched,
        // pitted and tarnished, with the factors on each material saying which temper it is. Projected
        // rather than unwrapped, like everything else here — and in the model's *own* space rather than
        // the world's, because this one revolves and a world-space field would swim across it as it
        // turned.
        //
        // The densities differ because the parts do. A chest plate half a metre across and a knee barrel
        // 80 mm wide want the same size of scratch on them, which under a projection is two numbers.
        Metal(model, "Shell", 5.5f);
        Metal(model, "Frame", 7.0f);
        Metal(model, "Joint", 11.0f);
        Metal(model, "Accent", 12.0f);

        // Cloth, hide, leather and skin are four roughnesses and four scales of the same field. The
        // numbers are what each surface is: a suit is coarse and matte, an eye is fine and wet.
        (string Name, float Rough, float Scale, float Detail)[] weights =
        [
            ("Hide", 1.00f, 380f, 0.34f),
            ("TRex_Skin_PBR", 1.00f, 420f, 0.30f),
            ("Ivory", 0.34f, 600f, 0.14f),
            ("Claw", 0.36f, 600f, 0.20f),
            ("TRex_Claw", 0.36f, 700f, 0.18f),
            ("TRex_Tooth", 0.32f, 700f, 0.12f)
        ];

        foreach (var (name, rough, scale, detail) in weights)
        {
            if (model.Materials.Find(name) is not { } material)
                continue;

            material.Roughness = rough;
            material.DetailScale = scale;
            material.DetailNormal = detail;
            material.DetailRough = detail * 0.8f;
            material.DetailTint = detail * 0.30f;
        }

        // Anything that is a light rather than a thing lit: the robot's visor and chest core. Over one so
        // it clears the bloom threshold after the tone curve has compressed it, the same as the room's
        // spotlight lenses and the seam under the turntable.
        if (model.Materials.Find("Glow") is { } glow)
        {
            glow.EmissiveColor = new Vector3(2.40f, 1.35f, 0.42f);
            glow.BaseColor = new Vector4(0.62f, 0.44f, 0.20f, 1f);
            glow.Roughness = 0.16f;
            glow.DetailNormal = 0f;
            glow.DetailRough = 0f;
        }

        // An eye should be wet, and a wet surface is a smooth one with nothing else going on. Detail on it
        // would be dust.
        foreach (var name in new[] { "Eye", "TRex_Eye", "TRex_Pupil" })
        {
            if (model.Materials.Find(name) is not { } eye)
                continue;

            eye.Roughness = 0.09f;
            eye.DetailNormal = 0f;
            eye.DetailRough = 0f;
        }
    }

    /// <summary>
    /// The gesture layer: whatever the file's second one-shot is, running additively over the base.
    ///
    /// Additive rather than overriding, and that is the whole demonstration. An overriding layer playing
    /// Wave would stop the legs, because the clip carries a rest pose for every bone the exporter wrote.
    /// An additive one contributes only the difference from the clip's own first frame, which is zero
    /// everywhere the animator did not key — so the arm waves and the walk carries on underneath.
    /// </summary>
    private static AnimationLayer Gesture(GltfModel model, string clip, string? maskUnder = null)
    {
        var layer = model.Animator.AddLayer("gesture", model.Clips);
        layer.Blend = AnimationBlend.Additive;
        layer.FadeDuration = 0.25f;

        if (maskUnder is not null && Find(model.Root, maskUnder) is { } bone)
            layer.Mask = AnimationMask.Under(bone);

        return layer;
    }

    /// <summary>
    /// The tour: one exhibit at a time, revolving, running through its own states on the spot.
    ///
    /// The scene only ever says <i>when</i>. What each change costs the caller is one line, and that is
    /// the claim being made — everything else in here is scheduling.
    /// </summary>
    public override void Update(Scene scene, double elapsed)
    {
        if (_exhibits.Count == 0)
            return;

        // `elapsed` is seconds since the scene was selected, not a frame delta — accumulating it makes a
        // clock that runs away quadratically, which is how this scene first came out with the mannequin
        // waving through every state instead of one.
        var slot = (int)(elapsed / Dwell) % _exhibits.Count;
        if (slot != _slot)
        {
            _slot = slot;
            _beat = -1;
            Show(slot);
        }

        var showing = _exhibits[slot];

        // Turned, not translated. One axis, one number, and the reason the room can be lit for a single
        // spot on the floor rather than for wherever a character has wandered to.
        showing.Holder.RotationDegrees = new Vector3(0f, (float)(elapsed * Revolve) % 360f, 0f);

        if (showing.Beats.Length == 0)
            return;

        var beat = (int)(elapsed % Dwell / Beat) % showing.Beats.Length;
        if (beat == _beat)
            return;

        _beat = beat;
        Cue(showing, beat);
    }

    /// <summary>Puts one exhibit on the stage and takes the others off it.</summary>
    private void Show(int slot)
    {
        for (var i = 0; i < _exhibits.Count; i++)
        {
            var piece = _exhibits[i];
            piece.Holder.IsVisible = i == slot;

            // Wound back rather than left where it was, so an exhibit always begins its turn from its
            // first state — otherwise the second time round it arrives mid-roar.
            if (i != slot && piece.Layer is { } layer)
                layer.Stop();
        }
    }

    private static void Cue(Showpiece piece, int beat)
    {
        var clip = piece.Beats[beat];

        if (beat != piece.GestureBeat)
        {
            piece.Model.Animator.CrossFade(clip);
            return;
        }

        // The layer is made on first use, so the line that makes it is next to the line that plays it and
        // reads as one thing.
        piece.Layer ??= Gesture(piece.Model, clip);
        piece.Layer.CrossFade(clip);
    }

    private static Node? Find(Node root, string name)
    {
        if (string.Equals(root.Name, name, StringComparison.OrdinalIgnoreCase))
            return root;

        foreach (var child in root.Children)
            if (Find(child, name) is { } found)
                return found;

        return null;
    }

    private static int Joints(GltfModel? model) => model?.Skins.Count > 0 ? model.Skins[0].Joints.Length : 0;

    private static int Clips(GltfModel? model) => model?.Clips.Count ?? 0;

    private static int Tris(GltfModel? model) =>
        model is null ? 0 : Meshes(model.Root).Sum(node => (node.Mesh?.Indices?.Length ?? 0) / 3);

    private static Node Wrap(GltfModel model, string name)
    {
        var holder = new Node { Name = name };

        foreach (var root in model.Root.Children.ToList())
            holder.Children.Add(root);

        return holder;
    }

    private static byte[]? Read(string file)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://Ava3D.Demo/Assets/{file}"));
            using var memory = new MemoryStream();
            stream.CopyTo(memory);

            return memory.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static GltfModel? LoadModel(string file, out int bytes)
    {
        var data = Read(file);
        bytes = data?.Length ?? 0;

        return data is null ? null : GltfLoader.LoadModel(data, file);
    }
}

#endif
