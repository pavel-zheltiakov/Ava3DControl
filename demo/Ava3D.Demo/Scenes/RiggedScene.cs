// The whole scene is newer than the published package: Animator, MorphShapes, MeshNode.Skin and
// Mesh.Skinning all arrived with skeletal animation and none of them exist in 12.1.0-preview.11. The
// public repository builds this same source against that package, so without this guard the site's demo
// does not compile at all — see the long comment in Ava3D.Demo.Desktop.csproj for why the two builds are
// told apart this way, and DemoCatalog for the matching guard on the entry.
//
// It comes back on its own at the next release, when the package has the API and the condition stops
// meaning anything.
#if !AVA3D_FROM_PACKAGE

using System.Numerics;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// A skeleton, three named clips and a set of shape sliders — the whole animation API on something built
/// from primitives, so the file it came from is not part of the demonstration.
///
/// Everything here is authored in this file: the joints are four nodes in a chain, the skin is a tube
/// whose vertices are weighted to the two joints they sit between, and the clips are keyframe arrays. That
/// is deliberate. A <c>.glb</c> would show the same thing and prove less, because the interesting part is
/// what the API looks like from the calling side, and a loaded model hides all of it behind one call.
/// </summary>
public sealed class RiggedScene : DemoScene
{
    /// <summary>How tall the creature is, and therefore how far apart its four joints are.</summary>
    private const float Height = 1.8f;

    private const int Joints = 4;

    /// <summary>
    /// How much geometry the body is built from, as a multiple of the default.
    ///
    /// <c>AVA3D_RIG_DENSITY=6</c> puts it at roughly the vertex count of a character somebody exported —
    /// about nineteen thousand — which is the case the CPU skinning measurement is about and which this
    /// scene at its normal size is nowhere near. See <c>docs/animation-followups-plan.md</c> §4.
    ///
    /// Only the skinned body scales. The head, the eyes and the plate are the same at any density,
    /// because what is being measured is the cost of posing vertices and they are not posed.
    /// </summary>
    private static int Density =>
        int.TryParse(Environment.GetEnvironmentVariable("AVA3D_RIG_DENSITY"), out var n) && n is > 0 and <= 32
            ? n
            : 1;

    private static float Segment => Height / (Joints - 1);

    private readonly List<(MeshNode Node, Vector3 Home)> _eyes = [];
    private Animator _animator = null!;
    private MorphShapes _shape = null!;
    private Material _eye = null!;
    private int _gesture = -1;

    /// <summary>The colours the eye is cycled through, so the material half of the panel has something to say.</summary>
    private static readonly (string Name, Vector4 Color)[] EyeColors =
    [
        ("amber", new Vector4(1.00f, 0.62f, 0.16f, 1f)),
        ("green", new Vector4(0.30f, 0.85f, 0.42f, 1f)),
        ("blue", new Vector4(0.32f, 0.55f, 1.00f, 1f)),
        ("red", new Vector4(0.95f, 0.26f, 0.28f, 1f))
    ];

    public override string Title => "Rigged";

    public override string Summary => "A skeleton, named clips, crossfades and shape sliders";

    public override string Notes =>
        """
        The body is one mesh bound to four joints. Every vertex carries four joint indices and four
        weights — Mesh.Skinning — and MeshNode.Skin names the nodes those indices point at along with the
        matrices that put the mesh into each joint's space. Posing runs on the CPU, in the same place the
        morph does, so it works on all five backends and picking and the camera's framing follow the pose
        without either of them knowing skinning exists.

        The three clips are named states: Idle loops, Wave and LookAround are gestures. Setting
        Animator.Default to Idle is what makes the other two one-shots that blend back to it; there is no
        state machine to configure and no completion callback to wire, and a clip's own file cannot say
        which of the two kinds it is.

        The head grows and shrinks on a morph target pair. Two opposed targets — head_large and
        head_small — fold into one signed parameter from −1 to 1, which is what the sliders on a character
        creator actually are. The eye colour is not a morph at all: it is Material.BaseColor on a named
        material, which is the other half of what "adjust the model" means and needs no import step.

        Nothing here advances a clock. The animator is in Scene.Animators, and the control moves it from
        the compositor's frame callback — the scene only says when to change state.

        The body is deliberately small. AVA3D_RIG_DENSITY=6 rebuilds it at about nineteen thousand
        vertices, which is what an exported character costs, and is the size the question "can this
        backend afford CPU skinning" is actually about.
        """;

    public override bool Animates => true;

    public override void Stage(Scene scene)
    {
        Staging.Neutral(scene, 3.4f);
        scene.Background = Color.FromRgb(20, 22, 30);
    }

    public override Scene Build()
    {
        var scene = new Scene();
        Stage(scene);

        var rig = BuildSubject()!;
        scene.Children.Add(rig);

        // Registered rather than ticked: Ava3DView advances everything in here once per rendered frame,
        // which is the whole point of the list. A scene that also called Advance would run at double speed.
        scene.Animators.Add(_animator);
        _animator.Default = "Idle";

        return scene;
    }

    /// <summary>
    /// The creature: a chain of joints, a tube skinned to them, and a head parented to the top joint.
    ///
    /// The head is <i>parented</i> rather than skinned, which is the ordinary way a rig mixes the two — a
    /// helmet, a hand prop, an eye. Only what has to bend needs weights, and everything else is cheaper as
    /// a child node.
    /// </summary>
    public override Node? BuildSubject()
    {
        // Staging.Neutral puts its floor a metre below the origin, and the rig is built standing on its
        // own zero — so it is dropped to meet it rather than left hovering.
        var rig = new Node { Name = "rig", Position = new Vector3(0f, -1f, 0f) };

        var shell = new Material
        {
            Name = "Shell",
            BaseColor = new Vector4(0.62f, 0.64f, 0.70f, 1f),
            Metallic = 0.1f,
            Roughness = 0.42f
        };

        var trim = new Material
        {
            Name = "Trim",
            BaseColor = new Vector4(0.18f, 0.20f, 0.26f, 1f),
            Metallic = 0.6f,
            Roughness = 0.30f
        };

        // Emissive as well as coloured, so the eye reads as a lit lens rather than a grey bead — and so
        // that changing BaseColor is visible at a glance, which is the point of it being here.
        _eye = new Material
        {
            Name = "Eye",
            BaseColor = EyeColors[0].Color,
            EmissiveColor = new Vector3(0.55f, 0.34f, 0.09f),
            Metallic = 0f,
            Roughness = 0.12f
        };

        // The skeleton. Each joint sits one segment above its parent, so joint k's rest position is
        // (0, k × Segment, 0) in the rig's space — which is what makes the inverse bind matrices below a
        // translation and nothing else.
        var joints = new Node[Joints];
        for (var k = 0; k < Joints; k++)
        {
            joints[k] = new Node
            {
                Name = k == 0 ? "base" : $"joint{k}",
                Position = k == 0 ? Vector3.Zero : new Vector3(0f, Segment, 0f)
            };

            if (k > 0)
                joints[k - 1].Children.Add(joints[k]);
        }

        rig.Children.Add(joints[0]);

        var inverseBind = new Matrix4x4[Joints];
        for (var k = 0; k < Joints; k++)
            inverseBind[k] = Matrix4x4.CreateTranslation(0f, -k * Segment, 0f);

        var skin = new Skin(joints, inverseBind) { Skeleton = joints[0] };

        var body = new MeshNode(Tube(), shell)
        {
            Name = "body",
            Skin = skin
        };

        rig.Children.Add(body);

        // The head, on the top joint. Its morph targets scale it about its own centre, so one signed
        // parameter runs from a small head to a large one through the shape as modelled.
        var headMesh = Primitives.Sphere(0.30f, 28, 20);
        var head = new MeshNode(WithSizeTargets(headMesh), shell) { Name = "head" };
        joints[^1].Children.Add(head);

        head.Position = new Vector3(0f, 0.22f, 0f);

        // On the surface of the head rather than inside it, and remembered, because a morph moves a mesh's
        // vertices and not its child nodes — so the eyes have to be told about the head changing size. That
        // is a fact about morph targets worth showing rather than hiding: a blend shape is geometry, and
        // anything attached to it is not carried along.
        foreach (var side in new[] { -1f, 1f })
        {
            var home = Vector3.Normalize(new Vector3(side * 0.42f, 0.20f, 1f)) * 0.29f;
            var eye = new MeshNode(Primitives.Sphere(0.072f, 18, 14), _eye)
            {
                Name = side < 0 ? "eye.L" : "eye.R",
                Position = home
            };

            head.Children.Add(eye);
            _eyes.Add((eye, home));
        }

        // Cylinder takes both radii before its height, so a plate is a wide short one: 0.46 at the top,
        // a little wider at the floor, 0.09 tall, raised by half of that because it is centred on its own
        // origin.
        rig.Children.Add(new MeshNode(Primitives.Cylinder(0.46f, 0.54f, 0.09f, 44), trim)
        {
            Name = "base plate",
            Position = new Vector3(0f, 0.045f, 0f)
        });

        _shape = new MorphShapes();
        _shape.Add("head_large", head, 0);
        _shape.Add("head_small", head, 1);

        _animator = new Animator(rig, [Idle(joints), Wave(joints), LookAround(joints)]);

        return rig;
    }

    /// <summary>
    /// The body: a tapered tube up the Y axis, every vertex weighted to the two joints it sits between.
    ///
    /// The weighting is the whole of what makes it bend. A vertex two thirds of the way from joint 1 to
    /// joint 2 takes a third of joint 1's matrix and two thirds of joint 2's, smoothed so the transition is
    /// not a crease — which is linear blend skinning, and is what every rig in every engine is doing.
    /// </summary>
    private static Mesh Tube()
    {
        var rings = 26 * Density;
        var around = 20 * Density;

        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var skinning = new List<JointBinding>();
        var indices = new List<uint>();

        for (var r = 0; r <= rings; r++)
        {
            var v = r / (float)rings;
            var y = v * Height;

            // Fat at the waist, narrow at both ends — a shape whose silhouette shows a bend clearly.
            var radius = 0.34f * (0.45f + 0.55f * MathF.Sin(MathF.PI * MathF.Pow(v, 0.85f)));

            var (j0, j1, weight) = Bind(y);

            for (var a = 0; a <= around; a++)
            {
                var u = a / (float)around;
                var angle = u * MathF.Tau;
                var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));

                positions.Add(new Vector3(dir.X * radius, y, dir.Z * radius));
                normals.Add(dir);
                uvs.Add(new Vector2(u, v));
                skinning.Add(new JointBinding(
                    (ushort)j0, (ushort)j1, 0, 0, new Vector4(1f - weight, weight, 0f, 0f)));
            }
        }

        var stride = around + 1;
        for (var r = 0; r < rings; r++)
        for (var a = 0; a < around; a++)
        {
            var i = (uint)(r * stride + a);
            indices.AddRange([i, i + (uint)stride, i + 1]);
            indices.AddRange([i + 1, i + (uint)stride, i + (uint)stride + 1]);
        }

        return new Mesh
        {
            Positions = [.. positions],
            Normals = [.. normals],
            TexCoords = [.. uvs],
            Skinning = [.. skinning],
            Indices = [.. indices],
            Name = "body"
        };
    }

    /// <summary>Which two joints claim a vertex at this height, and how much the upper one takes.</summary>
    private static (int Lower, int Upper, float Weight) Bind(float y)
    {
        var t = Math.Clamp(y / Segment, 0f, Joints - 1.0001f);
        var lower = (int)MathF.Floor(t);
        var fraction = t - lower;

        // Smoothstep rather than the raw fraction: a linear blend across a joint leaves a visible crease
        // at each end of the transition, where the rate of bending changes abruptly.
        var weight = fraction * fraction * (3f - 2f * fraction);

        return (lower, Math.Min(lower + 1, Joints - 1), weight);
    }

    /// <summary>
    /// The head mesh with an opposed pair of size targets on it: bigger, and smaller.
    ///
    /// A morph target is a displacement per vertex, so "scale by a fifth" is each position times 0.2 —
    /// which is worth seeing written down, because it is the whole of what a blend shape is.
    /// </summary>
    private static Mesh WithSizeTargets(Mesh head)
    {
        var larger = new Vector3[head.Positions.Length];
        var smaller = new Vector3[head.Positions.Length];

        for (var i = 0; i < head.Positions.Length; i++)
        {
            larger[i] = head.Positions[i] * 0.45f;
            smaller[i] = head.Positions[i] * -0.30f;
        }

        return new Mesh
        {
            Positions = head.Positions,
            Normals = head.Normals,
            TexCoords = head.TexCoords,
            MorphTargets = [larger, smaller],
            Indices = head.Indices,
            Name = head.Name
        };
    }

    /// <summary>A four-second sway that ends where it started, so it reads as a cycle.</summary>
    private static AnimationClip Idle(Node[] joints)
    {
        const int keys = 9;
        var times = new float[keys];
        for (var k = 0; k < keys; k++)
            times[k] = k / (float)(keys - 1) * 4f;

        var tracks = new List<AnimationTrack>();

        for (var j = 1; j < joints.Length; j++)
        {
            var amplitude = 0.055f * j;
            var phase = j * 0.5f;
            var values = new float[keys * 4];

            for (var k = 0; k < keys; k++)
            {
                var angle = amplitude * MathF.Sin(k / (float)(keys - 1) * MathF.Tau + phase);
                Write(values, k, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle));
            }

            tracks.Add(new AnimationTrack(
                joints[j], AnimationPath.Rotation, AnimationInterpolation.Linear, 4, times, values));
        }

        return new AnimationClip("Idle", tracks);
    }

    /// <summary>A lean and a swing of the top joint, over and back. A gesture, not a cycle.</summary>
    private static AnimationClip Wave(Node[] joints)
    {
        float[] times = [0f, 0.35f, 0.7f, 1.05f, 1.4f, 1.8f];

        var lean = Track(joints[1], Vector3.UnitZ, times, [0f, -0.16f, -0.20f, -0.20f, -0.16f, 0f]);
        var swing = Track(joints[3], Vector3.UnitZ, times, [0f, 0.55f, -0.35f, 0.55f, -0.20f, 0f]);
        var neck = Track(joints[2], Vector3.UnitZ, times, [0f, 0.22f, 0.10f, 0.22f, 0.10f, 0f]);

        return new AnimationClip("Wave", [lean, neck, swing]);
    }

    /// <summary>The head turning to look about: the same thing on a different axis, and three seconds long.</summary>
    private static AnimationClip LookAround(Node[] joints)
    {
        float[] times = [0f, 0.8f, 1.5f, 2.2f, 3f];

        var turn = Track(joints[3], Vector3.UnitY, times, [0f, -0.85f, 0f, 0.85f, 0f]);
        var body = Track(joints[2], Vector3.UnitY, times, [0f, -0.28f, 0f, 0.28f, 0f]);

        return new AnimationClip("LookAround", [body, turn]);
    }

    private static AnimationTrack Track(Node node, Vector3 axis, float[] times, float[] angles)
    {
        var values = new float[times.Length * 4];
        for (var k = 0; k < times.Length; k++)
            Write(values, k, Quaternion.CreateFromAxisAngle(axis, angles[k]));

        return new AnimationTrack(node, AnimationPath.Rotation, AnimationInterpolation.Linear, 4, times, values);
    }

    private static void Write(float[] values, int key, Quaternion q)
    {
        values[key * 4 + 0] = q.X;
        values[key * 4 + 1] = q.Y;
        values[key * 4 + 2] = q.Z;
        values[key * 4 + 3] = q.W;
    }

    /// <summary>
    /// Framed rather than auto-fitted, and close: the two things worth seeing are a bend of a few degrees
    /// at each joint and a head changing size, and a camera that fits the floor as well puts both of them
    /// inside a hundred pixels.
    /// </summary>
    public override bool FramesItself => true;

    public override void Frame(Camera camera)
    {
        camera.Target = new Vector3(0f, 0.12f, 0f);
        camera.Distance = 4.1f;
        camera.Yaw = 0.28f;
        camera.Pitch = 0.10f;
    }

    /// <summary>
    /// The application's half of the job, which is the part worth reading: decide when to change state,
    /// and move the two adjustable things. Nothing here touches a clock or a keyframe.
    /// </summary>
    public override void Update(Scene scene, double elapsed)
    {
        // A gesture every five seconds; Default = "Idle" is what brings it back in between.
        var slot = (int)(elapsed / 5.0);
        if (slot != _gesture)
        {
            _gesture = slot;
            _animator.CrossFade(slot % 2 == 0 ? "Wave" : "LookAround", 0.3f);
            var chosen = EyeColors[slot % EyeColors.Length].Color;
            _eye.BaseColor = chosen;
            _eye.EmissiveColor = new Vector3(chosen.X, chosen.Y, chosen.Z) * 0.55f;
            scene.Invalidate();
        }

        // One signed parameter over the two opposed targets, on a slow cycle so both ends are seen.
        var size = MathF.Sin((float)elapsed * 0.55f);
        _shape["head size"] = size;

        // The same arithmetic the targets do, applied to what is bolted to them. head_large displaces
        // every vertex by 0.45 of its own position and head_small by −0.30 of it, so the head's radius is
        // this — and the eyes ride it.
        var grown = 1f + 0.45f * MathF.Max(size, 0f) - 0.30f * MathF.Max(-size, 0f);

        foreach (var (eye, home) in _eyes)
        {
            eye.Position = home * grown;
            eye.Scale = new Vector3(grown);
        }
    }

    public override string? Caption
    {
        get
        {
            var state = _animator.Current is { } current
                ? $"{current.Name} · weight {current.Weight:0.00}"
                : "stopped";

            var eye = EyeColors[Math.Max(_gesture, 0) % EyeColors.Length].Name;
            return $"{state}   ·   head size {_shape["head size"]:+0.00;-0.00; 0.00}   ·   eye {eye}";
        }
    }

    public override TimeSpan TourDuration => TimeSpan.FromSeconds(20);
}

#endif
