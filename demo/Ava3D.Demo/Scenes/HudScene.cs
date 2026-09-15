using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// Two ways of putting words on a scene, in one picture, so the difference between them is the thing you
/// see rather than something you have to be told.
///
/// The plates that follow the drones are ordinary Avalonia <c>Border</c>s in an
/// <see cref="Ava3DOverlay"/> — real controls, laid out and drawn by Avalonia at the screen's own
/// resolution, positioned by the one number the 3D side owes them. The names on the plinths are
/// <see cref="LabelNode"/>s: geometry in the scene, lit by nothing, hidden by whatever stands in front of
/// them, shrinking with distance.
/// </summary>
public sealed class HudScene : DemoScene
{
    private const float Cycle = 18f;

    private readonly Node[] _drones = new Node[3];
    private Border[] _plates = [];
    private Border _waypoint = null!;

    public override string Title => "HUD and labels";

    public override string Summary => "Avalonia controls anchored to the scene, and text inside it";

    public override string Notes =>
        """
        Three drones circle a column. The plate over each one is an Avalonia Border with a TextBlock in
        it, sitting in an Ava3DOverlay — so it is styled, laid out and drawn by Avalonia, at the screen's
        own resolution, and every plate you see is text rather than a picture of text.

        The overlay does one thing: it asks the view where a world position lands on the control, and puts
        the plate there. Anchor says which part of the plate sits on the point — Bottom here, so a plate
        stands on the drone rather than covering it — and PixelOffset lifts it clear.

        Watch a drone pass behind the column. Its plate fades rather than vanishing, because a marker that
        blinks out and back is harder to follow than one that dims; that is Occlusion = FadeWhenHidden, and
        it costs one picking ray per plate each time the camera moves. Watch two drones cross and the
        nearer plate comes out in front: DepthSort, which is the projected depth written into ZIndex.

        The fourth plate is a waypoint, anchored two hundred metres out. Orbit until it leaves the picture
        and it slides to the edge and stays there pointing at where its target actually is — including
        when the target is behind you, which is the case every implementation of this gets wrong first,
        because a position behind the camera projects to the opposite side of the screen looking perfectly
        plausible.

        The names on the plinths are the other half. Those are LabelNodes — camera-facing quads with the
        text rendered into a texture — so they are in the scene: the column hides them, they shrink with
        distance, and a frame capture records them. The plates above are not in the scene at all, and a
        frame capture cannot see them however hard it looks.

        Which to use is not a matter of taste. Text that belongs to the world — signage, a nameplate on a
        hull, a readout on a console — goes in the scene. Text that belongs to the reader — a HUD, a
        callout, anything with a button in it — stays in Avalonia, where layout, bindings, hit-testing and
        input still work.
        """;

    public override SceneLook Look => SceneLook.Blueprint;

    public override bool Animates => true;

    public override void Frame(Camera camera)
    {
        camera.FieldOfView = 45f;
        camera.NearPlane = 0.15f;
        camera.FarPlane = 400f;
    }

    public override Node BuildSubject()
    {
        var root = new Node { Name = "hud" };

        // The column, which is what the plates get to hide behind.
        root.Children.Add(new MeshNode(
            Primitives.Cylinder(0.55f, 0.55f, 4.6f, 28),
            new Material { BaseColor = new Vector4(0.42f, 0.45f, 0.50f, 1f), Roughness = 0.7f })
        {
            Name = "column",
            Position = new Vector3(0f, 2.3f, 0f),
        });

        var tint = new[]
        {
            new Vector4(0.92f, 0.42f, 0.30f, 1f),
            new Vector4(0.36f, 0.74f, 0.92f, 1f),
            new Vector4(0.58f, 0.86f, 0.42f, 1f),
        };

        for (var i = 0; i < _drones.Length; i++)
        {
            var body = new MeshNode(
                Primitives.Box(0.42f, 0.18f, 0.42f),
                new Material { BaseColor = tint[i], Roughness = 0.35f, Metallic = 0.2f });

            _drones[i] = new Node { Name = $"drone {i + 1}" };
            _drones[i].Children.Add(body);
            root.Children.Add(_drones[i]);
        }

        // Two plinths with their names screwed to them — the in-scene half of the comparison.
        root.Children.Add(Plinth(new Vector3(-3.4f, 0f, 2.2f), "NORTH BAY"));
        root.Children.Add(Plinth(new Vector3(3.4f, 0f, 2.2f), "SOUTH BAY"));

        return root;
    }

    /// <summary>A block with a <see cref="LabelNode"/> standing over it.</summary>
    private static Node Plinth(Vector3 at, string text)
    {
        var node = new Node { Name = text, Position = at };

        node.Children.Add(new MeshNode(
            Primitives.Box(1.5f, 0.9f, 1.1f),
            new Material { BaseColor = new Vector4(0.30f, 0.32f, 0.36f, 1f), Roughness = 0.85f })
        {
            Position = new Vector3(0f, 0.45f, 0f),
        });

        node.Children.Add(new LabelNode
        {
            Text = text,
            // 0.26 world units tall, so it is legible from where the camera starts and small from the
            // back of the scene — which is the whole difference from the plates above.
            Height = 0.26f,
            Position = new Vector3(0f, 1.15f, 0f),
            Options = new TextOptions
            {
                Size = 64f,
                Bold = true,
                Color = new Vector4(0.93f, 0.95f, 1f, 1f),
                Outline = 3f,
                OutlineColor = new Vector4(0.05f, 0.06f, 0.09f, 1f),
            },
        });

        return node;
    }

    public override void Overlay(Ava3DOverlay overlay)
    {
        // Triangle-accurate occlusion, which is the default: with four markers the cheaper box test buys
        // nothing worth the marker that hides while it is still visible through a gap.
        overlay.Precision = OcclusionPrecision.Triangles;
        overlay.HiddenOpacity = 0.28;

        _plates = new Border[_drones.Length];

        for (var i = 0; i < _drones.Length; i++)
        {
            _plates[i] = Plate($"DRONE {i + 1}", Color.FromRgb(28, 34, 44));

            Ava3DOverlay.SetAnchor(_plates[i], OverlayAnchor.Bottom);
            Ava3DOverlay.SetPixelOffset(_plates[i], new Point(0, -16));
            Ava3DOverlay.SetOcclusion(_plates[i], OverlayOcclusion.FadeWhenHidden);
            Ava3DOverlay.SetDepthSort(_plates[i], true);
            Ava3DOverlay.SetWorldPosition(_plates[i], Vector3.Zero);

            overlay.Children.Add(_plates[i]);
        }

        // The waypoint. Two hundred metres out, so it leaves the picture almost immediately — and clamped
        // rather than hidden when it does, which is what a waypoint is for.
        _waypoint = Plate("BEACON  200 m", Color.FromRgb(52, 34, 20));

        Ava3DOverlay.SetWorldPosition(_waypoint, new Vector3(0f, 6f, -200f));
        Ava3DOverlay.SetOffScreen(_waypoint, OverlayOffScreen.ClampToEdge);
        Ava3DOverlay.SetBehindCamera(_waypoint, OverlayBehind.Clamp);

        overlay.Children.Add(_waypoint);
    }

    /// <summary>
    /// One plate. Built in code rather than in XAML because a demo scene is one file that can be copied
    /// out, and because what it is made of is the point: a Border, a TextBlock, and nothing else.
    /// </summary>
    private static Border Plate(string text, Color background) => new()
    {
        Background = new SolidColorBrush(background, 0.86),
        BorderBrush = new SolidColorBrush(Color.FromRgb(120, 150, 190)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(7, 3),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Child = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontFamily = new FontFamily("monospace"),
            Foreground = new SolidColorBrush(Color.FromRgb(226, 236, 248)),
        },
    };

    public override void Update(Scene scene, double elapsed)
    {
        var turn = (float)(elapsed / Cycle) * MathF.Tau;

        for (var i = 0; i < _drones.Length; i++)
        {
            // Different radii and speeds, so they cross each other as well as the column.
            var angle = turn * (1f + i * 0.35f) + i * MathF.Tau / 3f;
            var radius = 3.1f + i * 0.9f;
            var height = 2.4f + MathF.Sin(turn * 1.7f + i) * 0.7f;

            var at = new Vector3(MathF.Cos(angle) * radius, height, MathF.Sin(angle) * radius);
            _drones[i].Position = at;

            // The marker follows by being told where the thing it names has got to. Assigning an attached
            // property re-arranges the panel, so there is no per-frame work when nothing moves.
            if (i < _plates.Length)
                Ava3DOverlay.SetWorldPosition(_plates[i], at + new Vector3(0f, 0.12f, 0f));
        }
    }
}
