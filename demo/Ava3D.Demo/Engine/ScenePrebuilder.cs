using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Ava3D.Demo.Scenes;
#if !AVA3D_FROM_PACKAGE
using Avalonia;
#endif

namespace Ava3D.Demo.Engine;

/// <summary>
/// Scenes built before anybody asks for them, on a thread of their own, so choosing one is a swap.
///
/// <b>Why.</b> Picking a scene used to build it on the UI thread, there and then. For most scenes that is a
/// millisecond; for a quarter of them it is a generated texture set or a parsed glTF, and those were
/// measured between 10 ms and a second — Gallery 970 ms, Clock tower 570, the four board scenes 60 to 170,
/// Full PBR 90. Every one of those was a click that froze the window for that long before anything
/// happened. Building ahead moves all of it off the thread that answers the click.
///
/// <b>How.</b> One worker, below normal priority, keeps one finished copy of each scene on a shelf. It
/// builds the scenes nearest the one on screen first, forwards before backwards, because that is where the
/// next click and the tour are going. Taking a copy leaves a gap, and the worker fills it with a fresh one
/// — so every visit still gets a scene nobody has run, which is what the catalogue has always promised: a
/// scene's animation state cannot survive being revisited.
///
/// <b>What it holds.</b> Every scene, measured at 83 MB of managed memory and three seconds of one core
/// after start-up. That is fine on a desktop and not on a phone or in a browser tab, so those keep only
/// the scenes within <c>reach</c> of the one on screen and let the rest go as it moves.
///
/// <b>What it assumes.</b> That <see cref="DemoScene.Build"/> needs nothing from the UI thread. It does not:
/// a scene is meshes, materials, textures and lights, and none of those is thread-affine until a view is
/// given it. Every scene in the catalogue was built this way in a test run without a fault. Overlays are
/// controls and are not built here — the shell asks for them when the scene goes on screen.
/// </summary>
public sealed class ScenePrebuilder : IDisposable
{
    private readonly IReadOnlyList<Func<DemoScene>> _factories;
    private readonly DemoScene?[] _scenes;
    private readonly Scene?[] _built;
    private readonly ExceptionDispatchInfo?[] _failed;
    private readonly int _reach;
    private readonly object _gate = new();
    private readonly Thread _worker;

#if !AVA3D_FROM_PACKAGE
    /// <summary>
    /// A GPU offline renderer, shared with whoever owns it, so warming fills the registry the live view
    /// actually draws with when that view is on a GPU too — see <see cref="Warm"/>. Null for the CPU-only
    /// warm-up this class has always done.
    /// </summary>
    private readonly SceneRenderer? _gpu;
#endif

    private int _focus;
    private bool _stopping;

    /// <summary>
    /// Raised on the worker thread when a scene has been put on the shelf, with its index. A handler that
    /// touches controls posts to the UI thread.
    /// </summary>
    public event Action<int>? Ready;

    /// <param name="factories">The catalogue, in its own order. Indices here are indices there.</param>
    /// <param name="reach">How many scenes either side of the focus to keep ready. The whole catalogue when
    /// it is at least half its length.</param>
    /// <param name="gpu">
    /// A GPU offline renderer to warm with, kept and disposed by the caller. Null, or on the CPU itself,
    /// warms the CPU registry as this class always has.
    /// </param>
    public ScenePrebuilder(
        IReadOnlyList<Func<DemoScene>> factories, int reach
#if !AVA3D_FROM_PACKAGE
        , SceneRenderer? gpu = null
#endif
        )
    {
        _factories = factories;
        _scenes = new DemoScene?[factories.Count];
        _built = new Scene?[factories.Count];
        _failed = new ExceptionDispatchInfo?[factories.Count];
        _reach = Math.Max(1, reach);
#if !AVA3D_FROM_PACKAGE
        _gpu = gpu;
#endif

        _worker = new Thread(Run)
        {
            IsBackground = true,
            Priority = ThreadPriority.BelowNormal,
            Name = "Ava3D.Demo scene prebuilder"
        };

        _worker.Start();
    }

    /// <summary>The scene on screen, or about to be. What is built next is measured from here.</summary>
    public void Focus(int index)
    {
        lock (_gate)
        {
            _focus = index;

            // Out of reach is let go of, so a phone walking the catalogue holds five scenes rather than
            // collecting every one it passed.
            for (var i = 0; i < _scenes.Length; i++)
                if (!InReach(i))
                {
                    _scenes[i] = null;
                    _built[i] = null;
                }

            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>Whether a finished copy of the scene is waiting — or its build failed, which is also an answer.</summary>
    public bool IsReady(int index)
    {
        lock (_gate)
            return _scenes[index] is not null || _failed[index] is not null;
    }

    /// <summary>
    /// Takes the finished copy of a scene off the shelf, and starts building its replacement. False when there
    /// is none yet. A build that threw rethrows here, on the caller's thread, which is where it used to throw.
    /// </summary>
    public bool TryTake(int index, out DemoScene scene, out Scene built)
    {
        lock (_gate)
        {
            if (_failed[index] is { } failure)
            {
                _failed[index] = null;
                Monitor.PulseAll(_gate);
                failure.Throw();
            }

            if (_scenes[index] is { } ready && _built[index] is { } made)
            {
                _scenes[index] = null;
                _built[index] = null;
                Monitor.PulseAll(_gate);

                scene = ready;
                built = made;
                return true;
            }
        }

        scene = null!;
        built = null!;
        return false;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopping = true;
            Monitor.PulseAll(_gate);
        }
    }

    private void Run()
    {
        while (true)
        {
            int next;

            lock (_gate)
            {
                while ((next = Next()) < 0 && !_stopping)
                    Monitor.Wait(_gate);

                if (_stopping)
                    return;
            }

            DemoScene? scene = null;
            Scene? built = null;
            ExceptionDispatchInfo? failure = null;

            try
            {
                scene = _factories[next]();
                built = scene.Build();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }

            if (built is not null)
                Warm(built);

            lock (_gate)
            {
                if (_stopping)
                    return;

                // The focus may have moved on while this was building. Keep it only if it is still wanted.
                if (!InReach(next))
                    continue;

                _scenes[next] = scene;
                _built[next] = built;
                _failed[next] = failure;
            }

            Ready?.Invoke(next);
        }
    }

    /// <summary>
    /// Draws the scene once, one pixel square, and throws the pixel away.
    ///
    /// Building a scene is not all of the work of showing one. The first time a view looks at a fresh scene it
    /// fills caches that belong to the scene's own objects — an environment image filtered for reflections,
    /// the bounds and skins of a few hundred board parts — and it does that on the UI thread, in the click.
    /// Measured on the first visit: 12 ms for the environment map, 32 to 49 for the board, 53 for the gallery.
    /// <see cref="OfflineRenderer"/> builds the same snapshot through the same code, so one pixel of it here
    /// fills those caches on this thread instead. It changes nothing about the scene, and a scene it cannot
    /// draw is still a scene the view can; a failure here is not a failure of the build.
    ///
    /// With a GPU renderer to warm through, the pixel is drawn there instead: the caches filled are then
    /// the ones a GPU view shares — see <see cref="SceneRenderer"/> — rather than the CPU's, which a scene
    /// shown on a GPU never touches.
    /// </summary>
    private void Warm(Scene built)
    {
        try
        {
#if !AVA3D_FROM_PACKAGE
            if (_gpu is { Kind: not RendererKind.Software } gpu)
            {
                using var frame = gpu.RenderAsync(built, new Camera(), new PixelSize(1, 1)).GetAwaiter().GetResult();
                return;
            }
#endif
            OfflineRenderer.Render(built, new Camera(), 1, 1);
        }
        catch
        {
            // Warming is an optimisation. The view reports anything genuinely wrong when it draws.
        }
    }

    /// <summary>
    /// The nearest empty place on the shelf to the focus, or -1 when the shelf is full. Neighbours before the
    /// focus itself — the scene on screen cannot be picked again without leaving it first — and forwards
    /// before backwards, which is the way the steppers and the tour go.
    /// </summary>
    private int Next()
    {
        var count = _factories.Count;

        for (var distance = 1; distance <= count / 2; distance++)
        {
            if (Empty(_focus + distance) is var ahead and >= 0)
                return ahead;

            if (Empty(_focus - distance) is var behind and >= 0)
                return behind;
        }

        return Empty(_focus);

        int Empty(int index)
        {
            index = ((index % count) + count) % count;
            return InReach(index) && _scenes[index] is null && _failed[index] is null ? index : -1;
        }
    }

    private bool InReach(int index)
    {
        var count = _factories.Count;
        if (_reach * 2 + 1 >= count)
            return true;

        var distance = Math.Abs(index - _focus);
        return Math.Min(distance, count - distance) <= _reach;
    }
}
