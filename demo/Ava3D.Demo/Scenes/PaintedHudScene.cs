using System.Numerics;
using Avalonia;
using SkiaSharp;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// 2D painted over the view by the view itself: a telemetry plate drawn with an <see cref="SKCanvas"/>, and
/// a pane of glass whose shader bends the 3D picture behind it and nothing else, so the effect is on and off
/// in the same frame.
/// </summary>
public sealed class PaintedHudScene : DemoScene
{
    private const float Turn = 0.35f;

    private readonly Telemetry _plate = new();
    private readonly Pane _pane = new();
    private Node? _subject;

    public override string Title => "Painted HUD layers";

    public override string Summary => "2D the view paints over its own frame, and a shader that bends the scene";

    public override string Notes =>
        """
        Two layers in Ava3DView.Layers. The plate at the bottom left is drawn with an SKCanvas: a cut corner,
        hairlines, a gradient bar and text, the kind of HUD that is painted rather than laid out. The view
        paints it after its own frame, in the same pass, so it takes no Skia lease of its own. Each frame the
        scene changes two numbers on it and calls Invalidate; the plate is drawn again and the 3D scene is not
        rendered again for that.

        The right half is a pane of glass. It is a layer too, but painted through a LayerEffect: an SkSL
        shader that reads the 3D picture under the layer as `scene`, and ripples it wherever the pane is.
        Left of the pane edge the model is as rendered; behind the glass it wobbles and takes the glass's
        tint. The shader runs in Skia, where the view composites its frame, so it looks the same on Metal,
        Vulkan, OpenGL and the CPU.

        A layer is pixels, so it cannot be clicked. For a HUD with buttons, use controls in an Ava3DOverlay;
        the HUD and labels scene next door does.
        """;

    public override Node BuildSubject()
    {
        var group = new Node { Name = "subject" };
        group.Children.Add(new MeshNode(Primitives.Box(1.2f, 1.2f, 1.2f), Material.FromColor(0.78f, 0.52f, 0.28f)));
        group.Children.Add(new MeshNode(Primitives.Sphere(0.55f), Material.FromColor(0.25f, 0.55f, 0.85f))
        {
            Position = new Vector3(1.2f, 0.3f, 0.6f)
        });
        return _subject = group;
    }

    public override void Layers(IList<Ava3DLayer> layers)
    {
        layers.Add(_pane);
        layers.Add(_plate);
    }

    public override bool Animates => true;

    public override void Update(Scene scene, double elapsed)
    {
        if (_subject is not null)
            _subject.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)elapsed * Turn);

        _plate.Heading = (float)(elapsed * Turn * 180 / Math.PI % 360);
        _plate.Seconds = elapsed;
        _plate.Invalidate();

        // The pane's shader keeps its own clock; the layer only has to be painted each frame for it to run.
        _pane.Invalidate();
    }

    /// <summary>A plate painted with Skia: what a game's telemetry readout looks like when it is drawn, not laid out.</summary>
    private sealed class Telemetry : Ava3DLayer<(float Heading, double Seconds)>
    {
        public float Heading;
        public double Seconds;

        protected override (float, double) Capture() => (Heading, Seconds);

        protected override void Draw(SKCanvas canvas, (float Heading, double Seconds) frame, Size size)
        {
            // Bottom left: the demo's own panels sit along the top.
            canvas.Translate(0, (float)size.Height - 124);

            var plate = new SKPath();
            plate.MoveTo(16, 16);
            plate.LineTo(236, 16);
            plate.LineTo(252, 32);
            plate.LineTo(252, 104);
            plate.LineTo(16, 104);
            plate.Close();

            using var fill = new SKPaint { Color = new SKColor(12, 20, 30, 210), IsAntialias = true };
            using var edge = new SKPaint { Color = new SKColor(120, 200, 255, 200), IsStroke = true, StrokeWidth = 1, IsAntialias = true };
            canvas.DrawPath(plate, fill);
            canvas.DrawPath(plate, edge);

            using var hairline = new SKPaint { Color = new SKColor(120, 200, 255, 70), StrokeWidth = 1 };
            for (var y = 42f; y < 100; y += 8)
                canvas.DrawLine(24, y, 244, y, hairline);

            using var font = new SKFont(SKTypeface.Default, 13);
            using var text = new SKPaint { Color = new SKColor(200, 235, 255), IsAntialias = true };
            canvas.DrawText("HEADING", 26, 34, font, text);
            canvas.DrawText($"{frame.Heading:000.0}°", 176, 34, font, text);
            canvas.DrawText($"T+{frame.Seconds:0.0} s", 26, 96, font, text);

            // A gauge that sweeps with the heading, over a gradient that says where the ends are.
            using var gradient = new SKPaint
            {
                Shader = SKShader.CreateLinearGradient(new SKPoint(26, 0), new SKPoint(244, 0),
                    [new SKColor(60, 220, 140), new SKColor(250, 200, 60), new SKColor(250, 80, 60)], SKShaderTileMode.Clamp)
            };
            canvas.DrawRect(26, 58, 218, 6, gradient);
            using var marker = new SKPaint { Color = SKColors.White };
            canvas.DrawRect(26 + 218 * frame.Heading / 360f - 1, 52, 3, 18, marker);
        }
    }

    /// <summary>
    /// A pane of glass over the right half. The layer paints only the pane's shape; its effect uses that as a
    /// mask and ripples the scene behind it, so the scene is bent there and nowhere else.
    /// </summary>
    private sealed class Pane : Ava3DLayer<int>
    {
        public Pane()
        {
            Effect = new LayerEffect(
                """
                uniform shader layer;
                uniform shader scene;
                uniform float uTime;
                half4 main(float2 p) {
                    half glass = layer.eval(p).a;
                    float2 ripple = float2(sin(p.y * 0.07 + uTime * 2.6), cos(p.x * 0.05 + uTime * 1.9)) * 5 * glass;
                    half4 behind = scene.eval(p + ripple);
                    half3 tinted = mix(behind.rgb, behind.rgb * half3(0.7, 0.92, 1.0) + half3(0.02, 0.05, 0.08), glass);
                    return half4(tinted, 1);
                }
                """);
        }

        protected override int Capture() => 0;

        protected override void Draw(SKCanvas canvas, int frame, Size size)
        {
            using var shape = new SKPaint { Color = SKColors.White, IsAntialias = true };
            var left = (float)size.Width * 0.55f;
            canvas.DrawRoundRect(left, 24, (float)size.Width - left - 24, (float)size.Height - 48, 18, 18, shape);
        }
    }
}
