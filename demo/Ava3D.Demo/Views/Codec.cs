using System;
using Avalonia;
using SkiaSharp;

namespace Ava3D.Demo.Views;

/// <summary>
/// The caption band: a ship's console panel rather than a subtitle.
///
/// It was a rounded grey box with twelve-point body text in it, which is what a tooltip looks like. A
/// film that has spent sixty seconds building a place has earned a caption that belongs to that place,
/// and the things that make one belong are cheap: an angular frame with brackets at its corners, a face
/// that was drawn rather than chosen, and the small dishonesties of a screen — scanlines, a sweep, and
/// a signal that tears now and then. None of it is a bitmap and none of it is a font file; it is about
/// two hundred lines of geometry, so it is the same on desktop, in a browser, and on a phone.
///
/// Everything here is a function of one clock reading, handed in from the same frame clock that drives
/// the scene. That is deliberate and it is the same discipline the film itself runs under: no timers of
/// its own, no wall clock sampled inside a callback, nothing that can drift against what is being drawn.
/// A caption that flickers on its own schedule while the picture moves on another is a caption you
/// notice.
///
/// It is a layer on the view rather than a control over it: the view paints it after the 3D frame, in the
/// same pass, so a caption over a heavy scene cannot hold the window still, and a frame capture or a film
/// recording has the caption in it. What to show is decided on the UI thread in <see cref="Tick"/> and
/// drawn on the render thread from the <see cref="Frame"/> that copies it out.
/// </summary>
internal sealed class Codec : Ava3DLayer<Codec.Frame>
{
    /// <summary>Cap height of the face, in device-independent pixels, when there is room for it.</summary>
    private const double CapHeight = 26;

    private const double PadX = 30;
    private const double PadY = 17;

    /// <summary>How long the panel takes to arrive, and how long it takes to go.</summary>
    private const double FadeIn = 0.28, FadeOut = 0.45;

    /// <summary>
    /// How long the text takes to scan in behind its caret.
    ///
    /// Half a second rather than a third of one. The caret is the only other thing on this panel that
    /// moves sideways, and a scene that changes its caption every four seconds — as Motherboard does,
    /// once per merge — sweeps it across the words often enough for the speed to matter.
    /// </summary>
    private const double Reveal = 0.55;

    /// <summary>
    /// The signal fault: how many chances a second it gets, how likely each one is, how far it moves
    /// the words, and how much of its slot it takes to swell and settle again.
    ///
    /// These four numbers were tuned against a film whose captions are on screen for four seconds and
    /// are read at a glance, and they were wrong for everything else: a tear a second, snapping seven
    /// pixels sideways, is a caption you cannot read at all when the caption is a component's
    /// designator and its dimensions and it is up for fourteen seconds while you look at the part.
    /// Now it is a fault about every six seconds, half as far, and it arrives and leaves on a sine
    /// rather than on a step — which keeps the effect on a still frame and takes it off a moving one.
    /// </summary>
    private const double TearRate = 1.6, TearChance = 0.11, TearWidth = 6, TearHold = 0.34;

    /// <summary>What one drawing of the panel needs, copied out on the UI thread.</summary>
    internal sealed record Frame(string Shown, bool Wanted, double Clock, double Arrived, double Left, double Inset);

    private string? _wanted;
    private string _shown = string.Empty;

    private double _clock;
    private double _arrived = double.NegativeInfinity;
    private double _left = double.NegativeInfinity;

    // The text's paths, built on the render thread and kept while the caption and its size stay the same.
    private string[] _lines = [];
    private SKPath[] _drawn = [];
    private float[] _widths = [];
    private float _widest;

    private string _builtFor = string.Empty;
    private float _builtAt;

    /// <summary>
    /// How much of the view's right-hand side to keep clear, in device-independent pixels: the step pad's
    /// width while it is up — see MainView.
    /// </summary>
    public double Inset { get; set; }

    /// <summary>
    /// Advances the panel to <paramref name="seconds"/> and tells it what the scene wants shown.
    ///
    /// Called every frame whether there is a caption or not, and cheap when there is not: a panel that
    /// is neither up nor going down asks for no redraw at all, which is what keeps this off the bill for
    /// the twenty-three scenes that never show one.
    /// </summary>
    public void Tick(string? caption, double seconds)
    {
        _clock = seconds;

        if (caption != _wanted)
        {
            _wanted = caption;

            if (caption != null)
            {
                _shown = caption;
                _arrived = seconds;
            }
            else
            {
                _left = seconds;
            }
        }

        // Idle: nothing wanted, and whatever was last shown has finished leaving.
        if (_wanted == null && seconds - _left > FadeOut)
            return;

        Invalidate();
    }

    public void Reset()
    {
        _wanted = null;
        _shown = string.Empty;
        _arrived = double.NegativeInfinity;
        _left = double.NegativeInfinity;

        Invalidate();
    }

    protected override Frame Capture() => new(_shown, _wanted != null, _clock, _arrived, _left, Inset);

    protected override void Draw(SKCanvas canvas, Frame frame, Size size)
    {
        var fade = frame.Wanted
            ? Ease(Math.Clamp((frame.Clock - frame.Arrived) / FadeIn, 0, 1))
            : 1 - Ease(Math.Clamp((frame.Clock - frame.Left) / FadeOut, 0, 1));

        if (fade <= 0.004 || frame.Shown.Length == 0)
            return;

        var width = size.Width - frame.Inset;

        // Wide captions break, then shrink. A phone in portrait is 390 points across and one of these
        // lines is thirty-nine characters: shrinking alone would put it on screen at a seven-pixel cap
        // height, which is on screen in the sense that a barcode is. Two lines first, then whatever
        // shrink is still needed after that.
        var room = Math.Max(120, width - 40 - PadX * 2);
        var lines = Glyphs.Measure(frame.Shown, CapHeight) <= room ? [frame.Shown] : Break(frame.Shown);
        var widest = 1.0;

        foreach (var line in lines)
            widest = Math.Max(widest, Glyphs.Measure(line, CapHeight));

        var textSize = (float)Math.Min(CapHeight, CapHeight * room / widest);

        Text(frame.Shown, lines, textSize);

        var height = (float)(PadY * 2 + _lines.Length * textSize + (_lines.Length - 1) * textSize * 0.62);

        // Fourteen above the view's foot, where the band used to be pinned, and ten more inside it.
        var panel = SKRect.Create(
            (float)((width - (_widest + PadX * 2)) * 0.5),
            (float)size.Height - 14 - height - 10,
            (float)(_widest + PadX * 2),
            height);

        // The panel rises the last few pixels into place as it arrives, which is the whole difference
        // between a thing that appeared and a thing that was switched on.
        var lift = (float)((1 - fade) * 12);

        // The signal. A tear every so often, chosen from the clock rather than from a random source so
        // that two runs of the film glitch on the same frames — which matters, because the same film is
        // used to compare three renderers image by image.
        //
        // It swells and settles over the first third of its slot instead of switching on and off. A
        // step is what a real display does and it is also a jump in the middle of a word: the eye is
        // tracking the line, and there is nothing to track through a discontinuity. Half a second of
        // sine covers the same ground and can be read straight through.
        var slot = Math.Floor(frame.Clock * TearRate);
        var into = frame.Clock * TearRate - slot;
        var torn = Noise(slot) < TearChance && into < TearHold;
        var tear = torn
            ? (Noise(slot + 91) - 0.5) * TearWidth * Math.Sin(into / TearHold * Math.PI)
            : 0;

        // And a flicker in the backlight, always running, so the panel is never quite still. The dip
        // that goes with a tear rides on the tear's own strength rather than on the fact of it, so the
        // panel dims into the fault and comes back out of it instead of blinking.
        var glitch = Math.Abs(tear) / (TearWidth / 2);
        var lamp = fade * (0.93 + 0.07 * Math.Sin(frame.Clock * 31) - 0.16 * glitch);

        canvas.Save();
        canvas.Translate(0, lift);

        Plate(canvas, panel, lamp);
        Scanlines(canvas, panel, lamp, frame.Clock);
        Sweep(canvas, panel, lamp, frame.Clock);
        Caption(canvas, panel, textSize, lamp, (float)tear, frame);

        canvas.Restore();
    }

    private static void Plate(SKCanvas canvas, SKRect panel, double lamp)
    {
        using var body = Cut(panel, Math.Min(panel.Height * 0.34f, 22));

        using var fill = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, panel.Top), new SKPoint(0, panel.Bottom),
                [Shade(0x3A, 0x2C6BA8, lamp), Shade(0x86, 0x0B1B34, lamp), Shade(0xB4, 0x06101F, lamp)],
                [0f, 0.55f, 1f], SKShaderTileMode.Clamp)
        };

        canvas.DrawPath(body, fill);
        using (var edge = Line(Shade(0xD8, 0x8FE3FF, lamp), 1.4f))
            canvas.DrawPath(body, edge);

        // A second line inside the first. Two lines a couple of pixels apart is the cheapest thing that
        // says "instrument" rather than "box", and it costs one more path.
        var inner = SKRect.Inflate(panel, -5, -4);
        using var lip = Cut(inner, Math.Min(inner.Height * 0.34f, 18));
        using (var line = Line(Shade(0x50, 0x6FC8F0, lamp), 1))
            canvas.DrawPath(lip, line);

        // Corner brackets, standing off the plate. They are the detail that reads at a glance as a
        // targeting frame, and they are four L-shapes.
        using var mark = Line(Shade(0xE6, 0xBEF2FF, lamp), 2);
        var arm = Math.Min(panel.Height * 0.42f, 18);

        foreach (var (x, sx) in new[] { (panel.Left - 7, 1f), (panel.Right + 7, -1f) })
        foreach (var (y, sy) in new[] { (panel.Top - 6, 1f), (panel.Bottom + 6, -1f) })
        {
            canvas.DrawLine(x, y, x + arm * sx, y, mark);
            canvas.DrawLine(x, y, x, y + arm * sy, mark);
        }
    }

    /// <summary>A rectangle with its four corners cut off at 45°.</summary>
    private static SKPath Cut(SKRect r, float cut)
    {
        var path = new SKPath();
        path.MoveTo(r.Left + cut, r.Top);
        path.LineTo(r.Right - cut, r.Top);
        path.LineTo(r.Right, r.Top + cut);
        path.LineTo(r.Right, r.Bottom - cut);
        path.LineTo(r.Right - cut, r.Bottom);
        path.LineTo(r.Left + cut, r.Bottom);
        path.LineTo(r.Left, r.Bottom - cut);
        path.LineTo(r.Left, r.Top + cut);
        path.Close();
        return path;
    }

    private static void Scanlines(SKCanvas canvas, SKRect panel, double lamp, double clock)
    {
        canvas.Save();
        canvas.ClipRect(panel);

        using var line = Line(Shade(0x38, 0x000814, lamp), 1);
        var drift = (float)(clock * 9 % 3);

        for (var y = panel.Top - 3 + drift; y < panel.Bottom; y += 3)
            canvas.DrawLine(panel.Left, y, panel.Right, y, line);

        canvas.Restore();
    }

    private static void Sweep(SKCanvas canvas, SKRect panel, double lamp, double clock)
    {
        var phase = (float)(clock / 2.4 % 1);
        var band = SKRect.Create(panel.Left, panel.Top - 24 + phase * (panel.Height + 48), panel.Width, 24);

        canvas.Save();
        canvas.ClipRect(panel);

        using var glow = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, band.Top), new SKPoint(0, band.Bottom),
                [Shade(0x00, 0x9BE7FF, lamp), Shade(0x26, 0x9BE7FF, lamp), Shade(0x00, 0x9BE7FF, lamp)],
                [0f, 0.5f, 1f], SKShaderTileMode.Clamp)
        };
        canvas.DrawRect(band, glow);

        canvas.Restore();
    }

    private void Caption(SKCanvas canvas, SKRect panel, float size, double lamp, float tear, Frame frame)
    {
        // The scan runs through the whole caption rather than through each line, so a two-line caption
        // finishes its first line before it starts its second, the way a terminal would.
        var total = 0f;
        foreach (var width in _widths)
            total += width;

        // Whether the text is still being drawn is a question about the clock, and it has to be asked of the
        // clock.
        //
        // It used to be asked of the arithmetic — draw the caret wherever the scan has not reached the end of
        // a line — and that is the same question only if floating point says it is. It does not. The scan
        // carries one running total across the lines and takes each line's width off it as it goes, and
        // <c>(a + b) - a</c> is not <c>b</c>: on a two-line caption the second line's remainder lands about
        // six hundredths of a picometre short of that line's own width, the comparison stays true, and the
        // caret is left standing at the end of the last word for as long as the caption is up. It is one
        // sub-pixel of arithmetic and it is three pixels of bright blue on the screen — which is what makes
        // this class of bug worth naming rather than nudging with an epsilon. Sixteen per cent of two-line
        // captions did it, and none of the one-line ones, because a sum of one term is exact.
        var scanning = frame.Wanted && frame.Clock - frame.Arrived < Reveal;
        var scanned = total * (scanning ? (float)Math.Clamp((frame.Clock - frame.Arrived) / Reveal, 0, 1) : 1);

        using var glow = Line(Shade(0x3C, 0x54C8F5, lamp), 6.5f);
        using var stroke = Line(Shade(0xFF, 0xE9FBFF, lamp), 2.4f);
        using var red = Line(Shade(0x7A, 0xFF3B4E, lamp), 2.2f);
        using var cyan = Line(Shade(0x7A, 0x36F0FF, lamp), 2.2f);
        using var caret = new SKPaint { Color = Shade(0xE0, 0xBFF4FF, lamp) };
        var fringe = Math.Abs(tear) * 0.9f;

        for (var i = 0; i < _drawn.Length; i++)
        {
            var shown = Math.Clamp(scanned, 0, _widths[i]);
            scanned -= _widths[i];

            if (shown <= 0)
                break;

            // Lines are centred on each other, not ragged: a two-line caption in a panel cut to the
            // wider of them looks wrong hung on the left.
            var left = panel.Left + (panel.Width - _widths[i]) * 0.5f;
            var top = panel.Top + (float)PadY + i * size * 1.62f;

            canvas.Save();
            canvas.ClipRect(SKRect.Create(left - 4, top - size, shown + 8, size * 2.4f));
            canvas.Translate(left + tear, top);

            // Wide and dim under narrow and bright: a glow without a blur, which a blur filter could do
            // and a stroke does for nothing.
            canvas.DrawPath(_drawn[i], glow);

            // The fringe separates as far as the tear has moved, so the channels come apart with it
            // and close up again behind it. Fixed offsets under a tear that now swells would appear
            // at their full separation on the tear's first frame, which is the snap taken out above.
            if (fringe > 0.05f)
            {
                canvas.Translate(-fringe, 0);
                canvas.DrawPath(_drawn[i], red);
                canvas.Translate(fringe * 2, 0);
                canvas.DrawPath(_drawn[i], cyan);
                canvas.Translate(-fringe, 0);
            }

            canvas.DrawPath(_drawn[i], stroke);

            if (scanning && shown < _widths[i])
                canvas.DrawRect(SKRect.Create(shown, -3, 3, size + 6), caret);

            canvas.Restore();
        }
    }

    private void Text(string shown, string[] lines, float size)
    {
        if (_drawn.Length == lines.Length && _builtFor == shown && Math.Abs(_builtAt - size) < 0.01f)
            return;

        foreach (var old in _drawn)
            old.Dispose();

        _lines = lines;
        _drawn = new SKPath[lines.Length];
        _widths = new float[lines.Length];
        _widest = 1;

        for (var i = 0; i < lines.Length; i++)
        {
            (_drawn[i], _widths[i]) = Glyphs.Build(lines[i], size);
            _widest = Math.Max(_widest, _widths[i]);
        }

        _builtFor = shown;
        _builtAt = size;
    }

    private static SKPaint Line(SKColor colour, float width) => new()
    {
        Color = colour,
        IsAntialias = true,
        Style = SKPaintStyle.Stroke,
        StrokeWidth = width,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round
    };

    private static string[] Break(string text)
    {
        var middle = text.Length / 2;

        // A stop or a comma is only a better break than the middle if it is somewhere near the middle.
        // "A. Then a very long second clause" breaks after two characters otherwise.
        var reach = text.Length * 0.32;

        var split = At('.', reach);

        if (split < 0)
            split = At(',', reach);

        if (split < 0)
            split = At('\0', text.Length);

        return split < 0 ? [text] : [text[..split], text[(split + 1)..]];

        int At(char after, double within)
        {
            var best = -1;

            for (var i = 1; i < text.Length - 1; i++)
                if (text[i] == ' ' && (after == '\0' || text[i - 1] == after))
                    if (Math.Abs(i - middle) <= within &&
                        (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle)))
                        best = i;

            return best;
        }
    }

    /// <summary>A colour with its alpha scaled by how bright the panel is at the moment.</summary>
    private static SKColor Shade(byte alpha, uint rgb, double lamp) => new(
        (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb,
        (byte)Math.Clamp(alpha * lamp, 0, 255));

    private static double Ease(double t) => t * t * (3 - 2 * t);

    /// <summary>A repeatable 0..1 from a slot number, so the same frame glitches on every run.</summary>
    private static double Noise(double slot)
    {
        var h = (uint)(int)slot * 2654435761u;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return h / (double)uint.MaxValue;
    }
}
