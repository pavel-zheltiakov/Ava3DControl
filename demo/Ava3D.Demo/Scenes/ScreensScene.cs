using System.Numerics;
using Avalonia;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// <see cref="TextureProgram"/>: a surface whose picture is computed each time rather than stored.
///
/// The comparison is the scene. Three consoles run programs; the fourth wears a baked strip of eight
/// frames, which is what a screen like this costs when it is a texture — and it steps, because eight
/// frames is what was baked.
/// </summary>
public sealed class ScreensScene : DemoScene
{
    /// <summary>How many frames the baked screen has. Eight, which is what an atlas of this size costs.</summary>
    private const int Frames = 8;

    private TextureProgram? _sweep, _bars, _wave;
    private Material _baked = null!;
    private int _bakedFrame = -1;

    public override string Title => "Programmable screens";

    public override string Summary => "A material map computed by a small program, against a baked one";

    public override string Notes =>
        """
        Four consoles. The left three carry a TextureProgram on their emissive map — a small SkSL program,
        evaluated over the surface, with the scene's clock as an input. The right-hand one carries a baked
        eight-frame atlas, which is how a screen like this is usually done.

        Look at the right-hand one for a few seconds. It steps, because eight frames is what was baked, and
        it will step however long you watch. The others move continuously and will keep moving for as long
        as the demo runs, because there is no sequence to run out of.

        The cost is the other half of the comparison. Eight frames at 512 square is 8 MB for one screen in
        one colour; a wreck with seven kinds of screen in three phosphors is 168 pages and 168 MB, and it
        still steps. A program is one texture whatever it shows.

        What it costs instead is arithmetic. Evaluation is per pixel on the CPU and then an upload, which
        is about 20 ms for a 512-square image and 1.3 ms at 128 — so Size and UpdatesPerSecond are a
        budget rather than preferences. These three are 192 square at ten a second, which is about a
        millisecond of work between them per tick and reads as smooth as sixty from where the camera
        stands. LastEvaluation on each program says what it is actually costing.

        Programs created together are given different phases of their update period, so ten screens at ten
        a second do not all evaluate on the same frame and then nothing for a tenth of a second.

        The baked one shows the other half of the bargain. A material already on screen is not watched, so
        stepping its atlas means saying so — one call to Material.Refresh, and nothing else in this scene
        tells the renderer anything.

        A program computes an image, so it sees texture coordinates, the clock and its own constants —
        not the surface normal, not the view direction, not the scene behind it. Water that ripples its
        colour is one of these; water that bends what is behind it is not.

        ava3dNoise is in every program without being declared. The hash in every shader tutorial,
        fract(sin(x) * 43758.5453), is the one thing measured across two backends here that did not
        survive the crossing — the same picture came back 0.057 different against a bar of 0.002.
        """;

    public override SceneLook Look => SceneLook.Cosmic;

    public override bool Animates => true;

    public override void Frame(Camera camera)
    {
        camera.FieldOfView = 40f;
        camera.NearPlane = 0.1f;
        camera.FarPlane = 60f;
    }

    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(8, 10, 14);

        scene.Lights.Clear();
        scene.Lights.Add(new DirectionalLight
        {
            Direction = Vector3.Normalize(new Vector3(-0.3f, -0.5f, -0.8f)),
            Color = new Vector3(0.72f, 0.78f, 0.92f),
            Intensity = 0.9f,
            Ambient = 0.10f,
            AmbientColor = new Vector3(0.30f, 0.36f, 0.48f),
        });

        // A bench for the consoles to stand on, dark enough that the screens are the only bright thing.
        scene.Children.Add(new MeshNode(
            Primitives.Box(11f, 0.35f, 2.4f),
            new Material { BaseColor = new Vector4(0.10f, 0.11f, 0.14f, 1f), Roughness = 0.8f })
        {
            Position = new Vector3(0f, -0.18f, 0f),
            IsPickable = false,
        });
    }

    public override Node BuildSubject()
    {
        var bank = new Node { Name = "consoles" };

        // A radar sweep: the trailing wedge is the angle behind the sweep line, which is arithmetic on
        // atan rather than a stored gradient.
        _sweep = new TextureProgram(
            """
            uniform float2 uSize;
            uniform float  uTime;
            half4 main(float2 frag) {
                float2 p = frag / uSize * 2.0 - 1.0;
                float r = length(p);
                float lag = mod(uTime * 1.7 - atan(p.y, p.x), 6.2831853);
                float wedge = smoothstep(1.5, 0.0, lag) * smoothstep(1.0, 0.93, r);
                float rings = 0.10 * smoothstep(0.02, 0.0, abs(fract(r * 4.0) - 0.5) - 0.46);
                float blip = smoothstep(0.06, 0.0, distance(p, float2(0.42, 0.18)))
                           * (0.5 + 0.5 * sin(uTime * 6.0));
                float g = wedge * 0.9 + rings + blip;
                return half4(half3(0.30, 1.00, 0.48) * half(g), 1.0);
            }
            """) { Size = new PixelSize(192, 192), UpdatesPerSecond = 10 };

        // Scrolling status bars, with the noise the prelude supplies rather than a hash of one's own.
        _bars = new TextureProgram(
            """
            uniform float2 uSize;
            uniform float  uTime;
            half4 main(float2 frag) {
                float2 uv = frag / uSize;
                float row = floor(uv.y * 12.0);
                float speed = 0.15 + ava3dHash(row) * 0.5;
                float fill = fract(uv.x + uTime * speed);
                float on = step(fill, 0.30 + ava3dHash(row + floor(uTime * 0.7)) * 0.55);
                float gap = smoothstep(0.02, 0.06, abs(fract(uv.y * 12.0) - 0.5));
                float3 c = mix(float3(0.10, 0.55, 0.85), float3(0.95, 0.72, 0.20), ava3dHash(row));
                return half4(half3(c * on * gap), 1.0);
            }
            """) { Size = new PixelSize(192, 192), UpdatesPerSecond = 10 };

        // A waveform, plus the scan lines that make a phosphor screen read as one.
        _wave = new TextureProgram(
            """
            uniform float2 uSize;
            uniform float  uTime;
            half4 main(float2 frag) {
                float2 uv = frag / uSize;
                float t = uv.x * 9.0 + uTime * 3.0;
                float y = 0.5 + 0.26 * sin(t) * sin(t * 0.37 + 1.1)
                        + 0.05 * ava3dNoise(float2(t * 2.0, uTime));
                float line = smoothstep(0.035, 0.0, abs(uv.y - y));
                float scan = 0.82 + 0.18 * sin(uv.y * 150.0);
                float grid = 0.06 * step(0.97, max(fract(uv.x * 8.0), fract(uv.y * 8.0)));
                return half4(half3(0.45, 0.95, 1.00) * half(line * scan + grid), 1.0);
            }
            """) { Size = new PixelSize(192, 192), UpdatesPerSecond = 10 };

        bank.Children.Add(Console(-4.05f, "sweep", _sweep));
        bank.Children.Add(Console(-1.35f, "bars", _bars));
        bank.Children.Add(Console(1.35f, "wave", _wave));
        bank.Children.Add(Baked(4.05f));

        return bank;
    }

    /// <summary>One console: a case, and a screen on the front of it wearing the program.</summary>
    private static Node Console(float x, string name, TextureProgram program)
    {
        var node = new Node { Name = name, Position = new Vector3(x, 0f, 0f) };

        node.Children.Add(new MeshNode(
            Primitives.Box(2.4f, 2.0f, 0.5f),
            new Material { BaseColor = new Vector4(0.14f, 0.15f, 0.18f, 1f), Roughness = 0.55f })
        {
            Position = new Vector3(0f, 1.0f, 0f),
        });

        node.Children.Add(new MeshNode(
            Primitives.Box(2.0f, 1.6f, 0.06f),
            new Material
            {
                BaseColor = new Vector4(0.02f, 0.02f, 0.03f, 1f),
                Roughness = 0.25f,
                EmissiveColor = Vector3.One,
                // The program drives the emissive map. Nothing else about the material changes, and no
                // backend knows a program exists — it is a texture whose pixels are rewritten.
                EmissiveProgram = program,
            })
        {
            Name = $"{name} screen",
            Position = new Vector3(0f, 1.05f, 0.27f),
        });

        return node;
    }

    /// <summary>
    /// The contrast: the same screen from a baked strip of eight frames, stepped by
    /// <see cref="SpriteNode.UseFrame"/>'s arithmetic on a mesh's UV transform.
    /// </summary>
    private Node Baked(float x)
    {
        var node = new Node { Name = "baked", Position = new Vector3(x, 0f, 0f) };

        node.Children.Add(new MeshNode(
            Primitives.Box(2.4f, 2.0f, 0.5f),
            new Material { BaseColor = new Vector4(0.14f, 0.15f, 0.18f, 1f), Roughness = 0.55f })
        {
            Position = new Vector3(0f, 1.0f, 0f),
        });

        // One frame of the strip at a time: the u coordinate is scaled to an eighth and slid along, which
        // is what an atlas costs a host in arithmetic and is the cheap part of the bargain.
        _baked = new Material
        {
            BaseColor = new Vector4(0.02f, 0.02f, 0.03f, 1f),
            Roughness = 0.25f,
            EmissiveColor = Vector3.One,
            EmissiveTexture = BakedFrames(),
            UvScale = new Vector2(1f / Frames, 1f),
        };

        node.Children.Add(new MeshNode(Primitives.Box(2.0f, 1.6f, 0.06f), _baked)
        {
            Name = "baked screen",
            Position = new Vector3(0f, 1.05f, 0.27f),
        });

        return node;
    }

    /// <summary>
    /// Steps the baked screen through its eight frames — and nothing else, because the three programs
    /// keep their own time.
    ///
    /// Eight frames over the same 3.7 seconds the sweep takes, which is where the stepping comes from: it
    /// is not that the atlas is slow, it is that eight is all there is.
    /// </summary>
    public override void Update(Scene scene, double elapsed)
    {
        var frame = (int)(elapsed / 3.7 * Frames) % Frames;
        if (frame == _bakedFrame)
            return;

        _bakedFrame = frame;
        _baked.UvOffset = new Vector2(frame / (float)Frames, 0f);

        // A material is not watched, so a host that changes one already on screen has to say so — and that
        // one call is the whole of it, because the view rebuilds the snapshot when it hears. There is
        // deliberately no scene.Invalidate() beside it: this scene is where the claim gets checked.
        _baked.Refresh();
    }

    /// <summary>
    /// Eight frames of a sweep, in one image, as an atlas would hold them — and the reason this scene
    /// exists: 8 × 192² is 1.1 MB for one screen in one colour, and it still only has eight frames.
    /// </summary>
    private static Texture BakedFrames()
    {
        const int size = 192;
        const int frames = Frames;

        var pixels = new byte[size * frames * size * 4];

        for (var f = 0; f < frames; f++)
        {
            var phase = f / (float)frames * MathF.Tau;

            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var px = x / (float)size * 2f - 1f;
                var py = y / (float)size * 2f - 1f;
                var r = MathF.Sqrt(px * px + py * py);

                var lag = MathF.IEEERemainder(phase - MathF.Atan2(py, px), MathF.Tau);
                if (lag < 0) lag += MathF.Tau;

                var wedge = Math.Clamp(1f - lag / 1.5f, 0f, 1f) * (r < 0.93f ? 1f : 0f);
                var g = Math.Clamp(wedge * 0.9f, 0f, 1f);

                var i = (y * size * frames + f * size + x) * 4;
                pixels[i] = (byte)(0.30f * g * 255);
                pixels[i + 1] = (byte)(1.00f * g * 255);
                pixels[i + 2] = (byte)(0.48f * g * 255);
                pixels[i + 3] = 255;
            }
        }

        return Texture.FromPixels(pixels, size * frames, size, "baked sweep");
    }

    /// <summary>
    /// Programs hold a compiled effect, which is a native object. Nothing else in this folder needs
    /// <see cref="DemoScene.Retire"/>, and this is why it exists.
    /// </summary>
    public override void Retire()
    {
        _sweep?.Dispose();
        _bars?.Dispose();
        _wave?.Dispose();
        _sweep = _bars = _wave = null;
    }
}
