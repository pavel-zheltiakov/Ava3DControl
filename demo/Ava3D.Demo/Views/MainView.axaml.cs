using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Ava3D.Demo.Engine;
using Ava3D.Demo.Scenes;
using Ava3D.Demo.Story;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;

namespace Ava3D.Demo.Views;

public partial class MainView : UserControl
{
    private Ava3DView _view = null!;
    private Ava3DOverlay _hud = null!;
    private ComboBox _engineList = null!;
    private SceneBrowser _browser = null!;

    /// <summary>The steppers beside the menu button. Held because they are disabled with the browser.</summary>
    private Button _prevButton = null!, _nextButton = null!;

    private ToggleButton _menuToggle = null!;
    private TextBlock _topicName = null!, _sceneName = null!;

    /// <summary>The parts <see cref="Lay"/> moves about.</summary>
    private Grid _stage = null!;

    private WrapPanel _tools = null!;
    private Border _pane = null!, _scrim = null!;

    /// <summary>
    /// Whether the browser sits beside the picture rather than over it. Null until the first layout has said
    /// how wide the window is.
    /// </summary>
    private bool? _docked;
    private ToggleSwitch _autoToggle = null!, _storyToggle = null!, _soundToggle = null!;
    private ToggleSwitch _shadowsToggle = null!;

    /// <summary>
    /// Whether the next build of the film should start at the beginning rather than at the selected
    /// entry's cue. Set when the story switch is turned on, and cleared by the build that uses it.
    ///
    /// Deliberately not set by anything else. A run that names a scene — <c>AVA3D_SCENE</c>, or
    /// <c>?scene=</c> — is asking for that scene and gets it, and nothing else in the toolbar rebuilds the
    /// film at all: the sound switch opens and closes the device where the film stands, and changing
    /// engine restarts the process.
    /// </summary>
    private bool _storyFromTop;
    private TextBlock _sceneTitle = null!, _sceneNotes = null!;
    private TextBlock _noticeTitle = null!, _noticeReason = null!;
    private Border _notesPanel = null!, _engineNotice = null!;
    private Button _noticeAction = null!;
    private Border _restartAsk = null!;
    private TextBlock _restartQuestion = null!, _restartDetail = null!;
    private Button _restartYes = null!, _restartNo = null!;
    private Diagnostics _probe = null!;
    /// <summary>
    /// The caption band. A scene with a script says where you are in it here rather than in the notes,
    /// which are laid out to be read and not to be glanced at. It is a layer on the view — see Codec.cs.
    /// </summary>
    private readonly Codec _captionBand = new();
    private StackPanel _stepPad = null!;
    private Border _stepForward = null!, _stepBack = null!;

    /// <summary>Which way the viewer is asking to walk: keys, and the two buttons, summed. Kept as separate
    /// halves so a key released while a button is held does not stop him.</summary>
    private Vector2 _keys, _taps;

    /// <summary>
    /// Which walk keys are down, as a set.
    ///
    /// <b>It was two axis values and that is the bug.</b> Writing <c>_keys.Y = 0</c> on any key-up means
    /// the last key released speaks for both of the keys on that axis, so holding W, tapping S and letting
    /// go of S stops a walk that is still being asked for — and, far worse, a key-down whose key-up never
    /// arrives leaves the axis at one for ever. A browser tab loses its keyboard the moment anything else
    /// takes it: a system shortcut, a click on the browser's own furniture, the tab going to the
    /// background. Every one of those swallows the up and none of them swallows the down. A set cannot get
    /// into that state from a lost up alone, and <see cref="Release"/> empties it whenever the window stops
    /// listening — which is the other half of the same fix.
    /// </summary>
    private readonly HashSet<Key> _walking = [];

    /// <summary>The top level the walk keys are currently taken from. See <see cref="AttachWalkKeys"/>.</summary>
    private TopLevel? _walkTop;

    /// <summary>Whether the shell has already given the current scene the controls, so the handover is done
    /// once rather than on every frame.</summary>
    private bool _handedOver;

    /// <summary>What the notice is about, so its button knows which renderer to restart for.</summary>
    private BackendOption? _noticeOption;

    /// <summary>
    /// What the confirmation is about, and whether pressing yes now closes rather than restarts.
    ///
    /// The second is not the same question as <see cref="IEngineRelauncher.CanRelaunch"/>, because a head
    /// that believes it can restart can still fail to: the executable was there when the demo started and
    /// is not there now, the machine is out of process handles. The dialog answers that by changing into
    /// the one it can honour instead of closing on a promise it did not keep.
    /// </summary>
    private BackendOption? _askOption;

    private bool _askCloses;

    /// <summary>The caption currently on screen, so an unchanged one is not logged sixty times a second.</summary>
    private string? _shownCaption;

    /// <summary>
    /// The one list, and the switch that decides what picking an entry does. See <see cref="Contents"/>.
    /// </summary>
    private readonly IReadOnlyList<ContentEntry> _catalog = Contents.Entries;

    private DemoScene _current = null!;
    private Scene _currentScene = null!;

    /// <summary>
    /// Scenes built ahead of the click, while this view is on screen. Null for a measured run, which builds on
    /// demand the way it always has so that no probe number is taken beside a thread building sixty scenes.
    /// See <see cref="ScenePrebuilder"/>.
    /// </summary>
    private ScenePrebuilder? _prebuilder;

    /// <summary>
    /// The device the prebuilder warms scenes through when one can be had without a window — see
    /// <see cref="SceneRenderer"/>. Made once, on the first prebuild, and kept for the view's lifetime
    /// rather than the prebuilder's, since remaking a GPU device on every visit would cost more than the
    /// warming saves.
    /// </summary>
    private SceneRenderer? _offlineGpu;

    /// <summary>
    /// The film recorder, when <c>AVA3D_FILM</c> asked for one, and null every other time the demo runs.
    ///
    /// It takes the frame loop over completely — see <see cref="Record"/> — because what it needs from the
    /// clock is the opposite of what everything else here needs: the ordinary loop reads the compositor's
    /// time so the picture is smooth on a machine that is busy, and a recording supplies its own so the
    /// file is right on a machine that is busy. Both are the same rule, that the film is a function of the
    /// time it is asked for.
    /// </summary>
    private readonly Story.Recorder? _recorder = Story.Recorder.Open();

    /// <summary>Raised when a recording has written its last frame, so the head can shut down.</summary>
    public static event Action? FilmRecorded;

    /// <summary>
    /// An untouched camera, read for its defaults when a scene switch hands the next scene a clean one.
    ///
    /// A camera rather than four literals, so this cannot drift out of step with the control: whatever
    /// <see cref="Camera"/> considers a sensible field of view and clip range is by definition what a
    /// scene that sets neither should get. See <see cref="Select"/>.
    /// </summary>
    private static readonly Camera CameraDefaults = new();

    /// <summary>
    /// The frame clock's reading when the current scene opened, and whether we have one yet.
    ///
    /// Not a wall-clock time. See <see cref="Frame"/> — the difference is the whole reason animation
    /// looks smooth rather than merely running at the right average rate.
    /// </summary>
    private TimeSpan _sceneStarted;

    private bool _haveStart;

    /// <summary>Whether the current scene wants frames. Re-armed every frame while it does.</summary>
    private bool _animating;

    /// <summary>The scene that has actually been built, and the one asked for but not built yet.</summary>
    private int _shown = -1, _wanted = -1;

    /// <summary>
    /// How long the current scene has been on screen, for the automatic advance.
    ///
    /// Wall clock rather than the frame clock <see cref="Frame"/> runs on, because a scene that does not
    /// animate has no frame clock at all and still has to be moved on from.
    /// </summary>
    private readonly System.Diagnostics.Stopwatch _onScreen = new();

    private DispatcherTimer? _autoTimer;

    private MeshNode? _highlighted;
    private Material? _originalMaterial;

    /// <summary>Set while the picker is being rebuilt, so its own selection changes are not acted on.</summary>
    private bool _suppressEngineChange;

    /// <summary>What the engine picker was last built for, so it is only rebuilt when that changes.</summary>
    private RenderBackendKind? _listedActive;

    /// <summary>
    /// Latest render info from any live view, so a headless probe run can print it instead of relying
    /// on someone watching a window.
    /// </summary>
    public static RenderInfo? LastInfo { get; private set; }

    /// <summary>The view that is up, for a host head with news the control needs — see <see cref="ResetRenderer"/>.</summary>
    public static MainView? Current { get; private set; }

    /// <summary>
    /// The page has restored a lost WebGL context. Everything the renderer held in the old one is gone,
    /// and it cannot tell, since the restored context is the same object. Called from the browser head.
    /// </summary>
    public void ResetRenderer()
    {
        _view.ResetRenderer();
    }

    /// <summary>
    /// The title of the scene actually on screen, for the probe's report.
    ///
    /// Printed rather than assumed, because the two are not the same question: <c>AVA3D_SCENE</c> says what
    /// was asked for and this says what arrived. A harness that compares them cannot report a number for a
    /// scene that did not run — see <see cref="StartingScene"/>, which is where that happened.
    /// </summary>
    public static string OpenedScene { get; private set; } = "(none)";

    /// <summary>
    /// The same summary on every platform. Printed to the console, which is a terminal on desktop, the
    /// devtools console in a browser, logcat on Android and the device log on iOS — so one line of code
    /// gives every head a verifiable result without anyone watching a screen.
    /// </summary>
    /// <summary>
    /// The film's scripted cameras, checked against the things a person cannot walk through.
    ///
    /// Here rather than in the head that calls it for the same reason <see cref="Describe"/> is: the story
    /// is internal to this assembly, and the desktop, browser and mobile heads are not. One public line so
    /// every head can run the same check.
    /// </summary>
    public static string DescribeWalks() => Ground.Audit();

    public static string Describe(RenderInfo? info) => info is null
        ? "NO INFO — the view never rendered."
        : $"""

           ================ Ava3D ================
           renderer  : {info.Renderer}
           context   : {info.Context}
           host      : {HostPlatform.Describe(info.Device)}, {RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}, {Cores()}
           size      : {info.Size}
           perf      : {info.FramesPerSecond:F1} fps, {info.FrameMilliseconds:F2} ms/frame, {info.RenderMilliseconds:F2} ms/render, {info.FramesRendered} frames
           timing    : median {info.MedianFrameMilliseconds:F3}, p95 {info.P95FrameMilliseconds:F3} ms/frame; snapshot CPU {info.ScenePreparationMilliseconds:F3} ms; GPU {info.GpuMilliseconds?.ToString("F3") ?? "unavailable"} ms
           completion: median {info.MedianCompletedMilliseconds?.ToString("0.000") ?? "disabled"}, p95 {info.P95CompletedMilliseconds?.ToString("0.000") ?? "disabled"} ms CPU+GPU
           GPU window: median {info.MedianGpuMilliseconds?.ToString("0.000") ?? "unavailable"}, p95 {info.P95GpuMilliseconds?.ToString("0.000") ?? "unavailable"} ms; depth bytes {info.DepthMemoryBytes?.ToString() ?? "unavailable"}
           environment: {info.EnvironmentStatus}
           material  : {info.DebugView}; {(info.LinearHdr ? "linear HDR" : "compatibility colour")}; {string.Join("; ", info.MaterialDiagnostics)}
           pacing    : {info.PacingSummary ?? "uncapped, nothing late"} · repaint wait {info.RepaintWaitMilliseconds:F1} ms, worst {info.LongestRepaintWaitMilliseconds:F0} ms
           scene     : {OpenedScene}
           geometry  : {info.DrawCalls} draws, {info.Triangles:N0} triangles{(info.CullingSummary is { } c ? $" · culled {c}" : "")}
           snapshot  : {info.SceneRebuildSummary ?? "not rebuilt — the scene is static"}
           contact   : {info.ContactOcclusionStatus}
           shadow    : {info.ShadowedLights} lights, {info.ShadowUpdates} refreshes; {info.ShadowSummary ?? "none"}; {info.ShadowError ?? "no pass errors"}
           sampling  : {info.SampleCount} sample/pixel at {info.RenderScale:F2}x render scale{(info.NormalMapsDropped > 0 ? $" · {info.NormalMapsDropped} normal maps dropped for want of tangents" : "")}
           textures  : {info.Textures ?? "(none)"}; resident bytes {info.TextureMemoryBytes?.ToString() ?? "unavailable"}
           backends  : {string.Join(", ", info.AvailableBackends.Select(b => b.ToString()))}
           features  : {Features(info)}
           notice    : {DescribeNotice(info)}
           error     : {info.Error ?? "(none)"}
           =======================================
           """;

    /// <summary>
    /// The message on the picture, in the report from the terminal.
    ///
    /// The probe exists so the control can be verified without somebody watching a window, and this is
    /// the one thing it was still missing: what the person watching the window would be reading. It is
    /// composed from the library's own catalogue rather than restated here, so a probe run proves the
    /// sentence a user sees rather than a second sentence that agrees with it today.
    /// </summary>
    private static string DescribeNotice(RenderInfo info)
    {
        if (info.PreferredBackend == RenderBackendKind.Automatic ||
            info.PreferredBackend == info.ActiveBackend ||
            info.AvailableBackends.FirstOrDefault(o => o.Kind == info.PreferredBackend) is not { } option)
            return "(none)";

        return $"{EngineRelauncher.Headline(option)} {EngineRelauncher.Explain(option)}";
    }

    /// <summary>
    /// How many cores the runtime will admit to, which is not always how many the machine has.
    ///
    /// Worth printing because it is the one number that explains a CPU-renderer frame rate before anyone
    /// reads the code: the software backend shares its vertex pass across cores only when there is more
    /// than one, and a WebAssembly tab reports exactly one unless the application was published with
    /// <c>WasmEnableThreads</c> <i>and</i> the page it landed on is cross-origin isolated. This demo
    /// arranges both — see the browser head's <c>coi.js</c> — so "1 core" in a browser now means the
    /// arrangement did not hold, which is a thing to see rather than to guess at, and it is invisible
    /// everywhere else.
    ///
    /// And a browser number is the browser's rather than the machine's. It comes from
    /// <c>navigator.hardwareConcurrency</c>, which WebKit clamps at eight however many the machine has,
    /// so one Apple silicon Mac reports sixteen on the desktop, sixteen in Chrome and eight in Safari.
    /// Eight is then really all there is: the thread pool is sized from this number, so the clamp costs
    /// frames rather than only honesty. Nothing to chase — it is the platform's answer, and printing it
    /// is what makes two browsers on one machine explain their own difference.
    /// </summary>
    private static string Cores()
        => Environment.ProcessorCount == 1 ? "1 core" : $"{Environment.ProcessorCount} cores";

    /// <summary>
    /// The feature score and, when it is not full marks, which rows are missing.
    ///
    /// Names only. The reasons are a paragraph each and this line is meant to be read at a glance in a
    /// terminal, a devtools console, logcat or a device log — the panel is where a reason belongs.
    /// </summary>
    private static string Features(RenderInfo info)
    {
        if (info.Features.Count == 0)
            return "not checked — no frame has been drawn yet";

        var missing = info.Features.Where(f => !f.Supported).Select(f => f.Name).ToArray();

        return missing.Length == 0
            ? $"{info.Features.Count} of {info.Features.Count} — nothing this renderer cannot do"
            : $"{info.Features.Count - missing.Length} of {info.Features.Count} — missing " +
              string.Join(", ", missing);
    }

    public MainView()
    {
        AvaloniaXamlLoader.Load(this);

        _view = this.FindControl<Ava3DView>("View")!;
        Current = this;
        _hud = this.FindControl<Ava3DOverlay>("Hud")!;
        _browser = this.FindControl<SceneBrowser>("Browser")!;
        _engineList = this.FindControl<ComboBox>("EngineList")!;
        _menuToggle = this.FindControl<ToggleButton>("MenuToggle")!;
        _topicName = this.FindControl<TextBlock>("TopicName")!;
        _sceneName = this.FindControl<TextBlock>("SceneName")!;
        _stage = this.FindControl<Grid>("Stage")!;
        _tools = this.FindControl<WrapPanel>("Tools")!;
        _pane = this.FindControl<Border>("Pane")!;
        _scrim = this.FindControl<Border>("Scrim")!;
        _autoToggle = this.FindControl<ToggleSwitch>("AutoToggle")!;
        _storyToggle = this.FindControl<ToggleSwitch>("StoryToggle")!;
        _soundToggle = this.FindControl<ToggleSwitch>("SoundToggle")!;
        _shadowsToggle = this.FindControl<ToggleSwitch>("ShadowsToggle")!;
        _sceneTitle = this.FindControl<TextBlock>("SceneTitle")!;
        _sceneNotes = this.FindControl<TextBlock>("SceneNotes")!;
        _notesPanel = this.FindControl<Border>("NotesPanel")!;
        _engineNotice = this.FindControl<Border>("EngineNotice")!;
        _noticeTitle = this.FindControl<TextBlock>("EngineNoticeTitle")!;
        _noticeReason = this.FindControl<TextBlock>("EngineNoticeReason")!;
        _noticeAction = this.FindControl<Button>("NoticeAction")!;
        _restartAsk = this.FindControl<Border>("RestartAsk")!;
        _restartQuestion = this.FindControl<TextBlock>("RestartQuestion")!;
        _restartDetail = this.FindControl<TextBlock>("RestartDetail")!;
        _restartYes = this.FindControl<Button>("RestartYes")!;
        _restartNo = this.FindControl<Button>("RestartNo")!;
        _probe = this.FindControl<Diagnostics>("Probe")!;
        _stepPad = this.FindControl<StackPanel>("StepPad")!;
        _stepForward = this.FindControl<Border>("StepForward")!;
        _stepBack = this.FindControl<Border>("StepBack")!;

        // The catalogue's topics over the one list the rest of the shell indexes. Both run group after group,
        // so the running count is the index — see DemoCatalog.Scenes.
        var topics = new List<SceneBrowser.Topic>();
        var next = 0;

        foreach (var group in DemoCatalog.Groups)
        {
            var scenes = new List<SceneBrowser.Entry>();

            for (var i = 0; i < group.Scenes.Count; i++, next++)
                scenes.Add(new SceneBrowser.Entry(next, _catalog[next].Title, _catalog[next].Described.Summary));

            topics.Add(new SceneBrowser.Topic(group.Title, group.Icon, scenes));
        }

        _browser.Fill(topics);

        _browser.Picked += Want;

        // A tap on a scene is somebody who has found it, so a browser lying over the picture gets out of the
        // way. Beside the picture it stays: nothing is behind it.
        _browser.Chosen += () =>
        {
            if (_docked == false)
                _menuToggle.IsChecked = false;
        };

        _menuToggle.IsCheckedChanged += (_, _) => OnMenuToggled();
        _scrim.PointerPressed += (_, _) => _menuToggle.IsChecked = false;
        SizeChanged += (_, _) => Lay();

        _prevButton = this.FindControl<Button>("PrevButton")!;
        _nextButton = this.FindControl<Button>("NextButton")!;
        _prevButton.Click += (_, _) => Step(-1);
        _nextButton.Click += (_, _) => Step(1);

        // No camera input anywhere in the demo.
        //
        // Every scene here either frames itself from one angle that its notes are written about, or is
        // flown by a script. Handing the viewer the camera on top of that gives them one thing they can
        // do — leave — and half the scenes are a chart, a comparison or a shot list that means nothing
        // from the back. The Fit view button existed to undo it, which is the tell.
        //
        // Three lines, because orbit, pan and zoom are properties of the control rather than something it
        // insists on. An application that wants them leaves them alone; this one is a slide deck.
        //
        // With one exception, and it is the last thing the film does. When a scene says it has handed the
        // viewer the controls — see HandOver — orbit goes back on for exactly as long as that lasts. Pan
        // and zoom stay off either way: a person walking a deck cannot slide sideways without moving his
        // feet, and he certainly cannot pull the room towards him.
        _view.IsOrbitEnabled = false;
        _view.IsPanEnabled = false;
        _view.IsZoomEnabled = false;

        OnStep(_stepForward, 1f);
        OnStep(_stepBack, -1f);

        // The renderer the picker was last left on, applied before the first frame rather than after one,
        // so the demo opens on the engine you chose instead of switching under you a moment later.
        //
        // This is only half of remembering it, and it is the half a control can do. Moving a process
        // between Metal and OpenGL is an AppBuilder decision taken before any control exists, so the
        // desktop head reads the same setting on its way up. What is left for here is the CPU fallback,
        // which is the control's own decision, and putting the picker on what was asked for.
        if (DemoSettings.Engine is { } saved)
            _view.PreferredBackend = saved;

        // AVA3D_SAMPLES and AVA3D_RENDER_SCALE, so the two anti-aliasing levers can be measured from a
        // script rather than judged from a window. Both are read here and nowhere else; neither is
        // remembered in the settings file, because they are a measurement rather than a preference.
        if (int.TryParse(Environment.GetEnvironmentVariable("AVA3D_SAMPLES"), out var samples))
            _view.SampleCount = samples;

        if (double.TryParse(
                Environment.GetEnvironmentVariable("AVA3D_RENDER_SCALE"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var overSample))
            _view.RenderScale = overSample;

        // AVA3D_MAXFPS, for the same reason: a frame-rate ceiling is a claim about how often the view
        // draws, and the probe's own frames-a-second line is what checks it. Not a preference either —
        // an application sets MaxFrameRate from what it knows about the screen it is on.
        if (double.TryParse(
                Environment.GetEnvironmentVariable("AVA3D_MAXFPS"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var maxFps))
            _view.MaxFrameRate = maxFps;

        // AVA3D_ONDEMAND, the other half of the same question. A ceiling says how often the view may draw;
        // this says whether it draws at all when nothing has changed, and the two are independent. The
        // demo is a poor advertisement for it — most of these scenes animate, and a scene that animates is
        // a scene that changed — which is exactly why it is worth being able to point the probe at the
        // ones that do not.
        if (Environment.GetEnvironmentVariable("AVA3D_ONDEMAND") == "1")
            _view.RenderTrigger = RenderTrigger.OnDemand;

        // Before the first selection, because Select reads it to decide what to build. Assigned without
        // the handler attached, so restoring the setting is not itself a change to be acted on.
        _storyToggle.IsChecked = DemoSettings.Story && Contents.AnyFilmed;
        _storyToggle.IsEnabled = Contents.AnyFilmed;
        _storyToggle.IsCheckedChanged += (_, _) => OnStoryToggled();

        // Same shape as the story switch, and for the same reason: assigned before the handler is attached,
        // so restoring what was saved is not itself a change to be acted on.
        _soundToggle.IsChecked = DemoSettings.Sound;
        _soundToggle.IsCheckedChanged += (_, _) => OnSoundToggled();

        // Same shape again, and before the first selection for the same reason: Select applies this to the
        // scene it builds, so the switch has to already know its answer.
        _shadowsToggle.IsChecked = DemoSettings.Shadows;
        _shadowsToggle.IsCheckedChanged += (_, _) => OnShadowsToggled();

        // AVA3D_THREADS=0 holds the CPU renderer to one core, so the comparison the picker offers can also
        // be made from a probe run — which is the only way to put a number on it that anyone can check.
        if (Environment.GetEnvironmentVariable("AVA3D_THREADS") == "0")
            _view.SoftwareThreading = false;

        // Dismissed by clicking it. Nothing else in the demo is modal and this should not be either: it is
        // an explanation, and an explanation you have read is one you should be able to put away. The
        // button inside it is safe from this — Avalonia's Button marks the press handled, so it never
        // reaches the border — which is the difference between an action and a dismissal.
        _engineNotice.PointerPressed += (_, _) => _engineNotice.IsVisible = false;
        _noticeAction.Click += (_, _) => AskToRestart(_noticeOption);

        // The dialog is the opposite: modal, and the only way past it is to answer it. Escape and a click
        // on the dim part are both "not now", which is the safe answer — the destructive one is a button
        // that says what it does.
        _restartYes.Click += (_, _) => ConfirmRestart();
        _restartNo.Click += (_, _) => CloseAsk();
        _restartAsk.PointerPressed += (_, e) =>
        {
            if (ReferenceEquals(e.Source, _restartAsk))
                CloseAsk();
        };

        _autoToggle.IsCheckedChanged += (_, _) => UpdateAuto();
        _engineList.SelectionChanged += (_, _) => OnEngineSelected();

        _view.Picked += OnPicked;
        _view.PropertyChanged += (_, e) =>
        {
            if (e.Property == Ava3DView.InfoProperty)
                ShowInfo(_view.Info);
        };

        // AVA3D_SCENE picks a starting scene by index or by name, so a probe run can land on the one it
        // wants to measure without anyone clicking.
        Want(StartingScene());

        _autoToggle.IsChecked = Environment.GetEnvironmentVariable("AVA3D_TOUR") == "1";
        StartRoute();

        // There was no TopLevel to ask for frames from when the first scene was selected.
        //
        // This used to also measure the window and collapse the notes on anything small, because the notes
        // are three or four paragraphs and on a phone they were the whole screen. They now start closed
        // everywhere, so the rule has nothing left to decide.
        AttachedToVisualTree += (_, _) =>
        {
            RequestFrame();
            AttachWalkKeys();
            StartPrebuilding();
        };

        DetachedFromVisualTree += (_, _) =>
        {
            DetachWalkKeys();
            StopPrebuilding();

            // This view is the whole application's content on every head here, so its detachment is the
            // application's exit; the GPU device made for warming goes down with it.
            _offlineGpu?.Dispose();
            _offlineGpu = null;
        };

        // Once warm, say what happened. This is how the browser, Android and iOS heads get verified.
        //
        // The self-test goes out with it, on every head, unasked. It is about two hundredths of a second
        // and it is the only way to compare two browsers on anything but screenshots: the software
        // renderer speckles wrongly-coloured triangles across the Safari build and draws the same
        // WebAssembly correctly in Chrome, and a picture of that is not evidence anybody can act on. Four
        // checksums over fixed inputs are. Open the page in both, copy both blocks, diff — the first line
        // that disagrees is the stage the fault is in. See Ava3D.SelfTest.
        DispatcherTimer.RunOnce(
            () =>
            {
                Console.WriteLine(Describe(LastInfo));
                Console.WriteLine(SelfTest.Run());
            },
            TimeSpan.FromSeconds(12));
    }

    /// <summary>
    /// AVA3D_STORY_AT=&lt;seconds&gt; opens the film at that second whatever the picker's cue says.
    ///
    /// The cues are the moments features are on screen, which is the right thing for a viewer and the
    /// wrong thing for checking a chapter: most of a chapter is the walk between the cues, and a capture
    /// can only be taken forwards from where the film was started. This is how a frame of the corridor, or
    /// of a hand-over, gets looked at at all.
    /// </summary>
    private static float? StoryAt =>
        float.TryParse(Environment.GetEnvironmentVariable("AVA3D_STORY_AT"), out var at) && at >= 0f
            ? at
            : null;

    /// <summary>
    /// Freezes every scene at a fixed number of seconds, so a captured frame is the same picture twice.
    ///
    /// <c>AVA3D_SCENE_AT</c> for the ordinary scenes, and it exists for the same reason a capture does:
    /// the only way to say a renderer change moved no pixel is to photograph the same thing before and
    /// after. Scene time is normally the compositor's clock, so <c>AVA3D_CAPTURE_FRAME=30</c> lands on
    /// frame thirty at whatever moment frame thirty happened to arrive — which is a different moment on
    /// every run, and therefore a different picture of any scene that moves. Measured: of six scenes
    /// captured twice on three backends, only the two that hold still came back byte-identical.
    ///
    /// Zero is a legal value and means the first instant, which is why this is a nullable rather than a
    /// default of zero.
    /// </summary>
    private static double? SceneAt =>
        double.TryParse(Environment.GetEnvironmentVariable("AVA3D_SCENE_AT"), out var at) && at >= 0d
            ? at
            : null;

    /// <summary>
    /// The scene to open on. Accepts an index or a case-insensitive title prefix, because a probe script
    /// reads better as AVA3D_SCENE=pbr than as AVA3D_SCENE=11.
    ///
    /// <b>A name that matches nothing is a failure, not a default.</b> This used to return 0, and what
    /// that produced was a measurement of the wrong scene under the right label: <c>AVA3D_SCENE=ClockTower</c>
    /// does not prefix-match the title "Clock tower", so <c>tools/bench.sh --scenes ClockTower</c> reported
    /// one draw and twelve triangles — <c>HelloCube</c>, measured and labelled as something else. A release
    /// gated on draw counts cannot be gated by a harness that can do that, so this throws, and the process
    /// dies with the list of titles it would have accepted.
    ///
    /// Spaces are ignored on both sides of the comparison for the same reason the match is a prefix: a
    /// script naming a scene should not have to quote it.
    /// </summary>
    private int StartingScene()
    {
        var wanted = Environment.GetEnvironmentVariable("AVA3D_SCENE");
        if (string.IsNullOrWhiteSpace(wanted))
            return 0;

        if (int.TryParse(wanted, out var index))
            return index >= 0 && index < _catalog.Count
                ? index
                : throw new ArgumentOutOfRangeException(
                    "AVA3D_SCENE", wanted,
                    $"there are {_catalog.Count} scenes, numbered 0 to {_catalog.Count - 1}");

        return IndexOf(wanted, "AVA3D_SCENE");
    }

    /// <summary>The scene whose title starts with <paramref name="wanted"/>, spaces ignored, or a thrown list of the titles.</summary>
    private int IndexOf(string wanted, string variable)
    {
        for (var i = 0; i < _catalog.Count; i++)
            if (Squashed(_catalog[i].Title).StartsWith(Squashed(wanted), StringComparison.OrdinalIgnoreCase))
                return i;

        throw new ArgumentException(
            $"{variable}=\"{wanted}\" matches no scene. The titles are: " +
            string.Join(", ", _catalog.Select(s => s.Title)),
            variable);
    }

    /// <summary>A title with its spaces taken out, so AVA3D_SCENE=ClockTower finds "Clock tower".</summary>
    private static string Squashed(string text) => text.Replace(" ", string.Empty);

    /// <summary>A capture armed for the first frame of the scene the route is switching to. See <see cref="StartRoute"/>.</summary>
    private string? _routeCapture;

    /// <summary>
    /// <c>AVA3D_ROUTE=Matcap,Textures</c> walks the named scenes in turn, <c>AVA3D_ROUTE_SECONDS</c> apart
    /// (three by default), starting from wherever <c>AVA3D_SCENE</c> opened — a scripted switch and back,
    /// for a probe run that measures what a second visit costs. With <c>AVA3D_CAPTURE</c> set, the first
    /// frame drawn of each stop is written beside it, numbered, so a stand-in on that frame can be seen
    /// rather than argued about. Set <c>AVA3D_CAPTURE_FRAME=0</c> with it, or the arms wait for frame 120.
    /// </summary>
    private void StartRoute()
    {
        var route = Environment.GetEnvironmentVariable("AVA3D_ROUTE");
        if (string.IsNullOrWhiteSpace(route))
            return;

        var stops = route
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => IndexOf(name, "AVA3D_ROUTE"))
            .ToArray();

        var dwell = double.TryParse(Environment.GetEnvironmentVariable("AVA3D_ROUTE_SECONDS"), out var seconds) && seconds > 0
            ? seconds
            : 3;

        var capture = Environment.GetEnvironmentVariable("AVA3D_CAPTURE");
        var step = 0;
        DispatcherTimer? timer = null;

        timer = new DispatcherTimer(TimeSpan.FromSeconds(dwell), DispatcherPriority.Background, (_, _) =>
        {
            if (step >= stops.Length)
            {
                timer!.Stop();
                return;
            }

            if (capture is { Length: > 0 })
                _routeCapture = System.IO.Path.ChangeExtension(capture, null) + $"-{step}.png";

            Want(stops[step++]);
        });

        timer.Start();
    }

    /// <summary>
    /// One animation frame: advance the scene, hand it the camera, and show whatever it has to say.
    ///
    /// <paramref name="now"/> is the compositor's frame clock, and both halves of that matter.
    ///
    /// It is the <i>compositor's</i>, so a frame is produced for every frame that will be drawn, instead
    /// of by a timer running at whatever rate it was asked for. This used to be a 16 ms
    /// <c>DispatcherTimer</c> at background priority feeding a renderer running at 118 fps: the scene
    /// advanced about sixty-two times a second, was drawn about a hundred and eighteen, and the two had
    /// nothing to do with each other. Roughly every other drawn frame therefore showed the same instant
    /// as the one before it, in a pattern that drifted — which is exactly what "everything jitters up and
    /// down" looks like, and no amount of smoothing inside the scene can fix it, because the scene was
    /// already producing the right answer for the wrong times.
    ///
    /// And it is a <i>clock</i> rather than <c>DateTime.UtcNow</c> sampled inside the callback. A film
    /// that is a pure function of time is only smooth if the time it is asked for is the time the frame
    /// will be shown at; reading the wall clock at the top of a callback that runs behind input handling
    /// and layout measures when the timer got round to us, which is not the same thing and is not even
    /// monotonic in its spacing.
    ///
    /// The camera is pushed to the renderer only for a scene that says it drives one. Every other scene
    /// leaves the camera entirely to mouse input, and a message per frame telling the render thread that
    /// nothing moved is a message worth not sending.
    /// </summary>
    private void Frame(TimeSpan now)
    {
        if (!_animating)
            return;

        // A recording drives itself, on a clock of its own. Nothing below this line runs during one.
        if (_recorder is { } film)
        {
            Record(film);
            return;
        }

        if (!_haveStart)
        {
            _sceneStarted = now;
            _haveStart = true;
        }

        _current.Update(_currentScene, _view.Camera, SceneAt ?? (now - _sceneStarted).TotalSeconds);

        if (_current.DrivesCamera)
            _view.InvalidateCamera();

        HandOver(_current.WantsControl);

        ShowCaption(_current.Caption, now.TotalSeconds);
        RequestFrame();
    }

    /// <summary>
    /// One frame of a recording: put the film where the file wants it, ask for the picture, wait for it.
    ///
    /// The three states are a queue of one. While the renderer still owes us the last frame nothing moves —
    /// that wait is the only thing making the run regular, because the compositor draws when it draws and a
    /// film advanced on the callback instead would be sampled wherever it happened to have got to. Then the
    /// warm-up, which draws the opening second over and over and throws it away while the room's textures
    /// arrive. Then the film itself, one arithmetic step per written frame.
    ///
    /// Where the ordinary loop passes the compositor's clock, this passes <c>film.Second</c>. Everything
    /// downstream is unchanged and cannot tell the difference, which is the whole reason a film built as a
    /// function of time can be recorded at all.
    /// </summary>
    private void Record(Story.Recorder film)
    {
        if (film.Waiting)
        {
            RequestFrame();
            return;
        }

        // The film cannot say how long it is until it has been built, so this is asked once, here, rather
        // than guessed at when the switch was read.
        //
        // Anything other than the film is refused rather than recorded. The recorder turns the story on
        // itself, so landing here means something overrode it — AVA3D_STORY=0, or a scene with no cue — and
        // the two ways of being wrong are both silent otherwise: an endless run with no end to measure
        // against, or a reel of a rotating cube that took twenty minutes to write.
        if (film.Until <= 0f)
        {
            if (_current is PbrCalibrationScene)
            {
                film.Measure(20f);
            }
            else if (_current is StoryScene story && story.Length > 0f)
            {
                film.Measure(story.Length);
            }
            else if (_current is { Animates: true } scene && scene.TourDuration > TimeSpan.Zero)
            {
                // A standalone scene the caller asked for by name, with the story off — see Recorder.Open. One
                // tour of it is one run through whatever it does, and its clock is the one Update is handed.
                film.Measure((float)scene.TourDuration.TotalSeconds);
            }
            else
            {
                Console.WriteLine(
                    $"[Ava3D.Demo] AVA3D_FILM records the film, and this run is on '{_current.Title}'. "
                    + "Leave AVA3D_STORY alone, or pick a scene the film passes through.");

                FilmRecorded?.Invoke();
                return;
            }

        }

        if (film.AtEnd)
        {
            Console.WriteLine(film.Close());
            FilmRecorded?.Invoke();
            return;
        }

        _current.Update(_currentScene, _view.Camera, film.Second);

        if (_current.DrivesCamera)
            _view.InvalidateCamera();

        if (!film.Warm)
        {
            film.Warming();
            RequestFrame();
            return;
        }

        // Armed after the film has been moved and before the frame is asked for, so what the renderer draws
        // next is the second this is about to be filed under.
        film.Arm(_current.Caption, _current is PbrCalibrationScene ? _view.Camera : null);
        RequestFrame();
    }

    /// <summary>
    /// Asks for the next frame. Re-armed from inside <see cref="Frame"/> rather than repeating, because
    /// that is what stops frames queueing up behind a slow one.
    /// </summary>
    private void RequestFrame()
    {
        if (_animating && TopLevel.GetTopLevel(this) is { } top)
            top.RequestAnimationFrame(Frame);
    }

    /// <summary>Starts or stops the frame loop, and restarts the current scene's clock when it starts.</summary>
    private void Animate(bool on)
    {
        if (on && !_animating)
        {
            _animating = true;
            RequestFrame();
            return;
        }

        _animating = on;
    }

    /// <summary>
    /// Hands the caption and the frame clock to the panel, every frame.
    ///
    /// Every frame rather than on change, because the panel animates: it fades, it scans its text in
    /// behind a caret, its scanlines crawl and its signal tears. It is given the compositor's clock
    /// reading — the same one the scene is advanced with — so that what it does is locked to what is
    /// being drawn rather than to a timer of its own. The change detection that used to live here is
    /// down to the one thing that still needs it, which is not writing a line to the console sixty times
    /// a second.
    /// </summary>
    private void ShowCaption(string? text, double seconds)
    {
        if (text != _shownCaption)
        {
            _shownCaption = text;

            if (Environment.GetEnvironmentVariable("AVA3D_CAPTIONS") == "1")
                Console.WriteLine($"[caption] {(text ?? "(cleared)")}");
        }

        _captionBand.Tick(text, seconds);
    }

    /// <summary>
    /// One scene on or back, in catalogue order — which is the browser's order, topic after topic, so the
    /// arrows walk the tree the reader can see.
    /// </summary>
    private void Step(int delta) => Want((_wanted + delta + _catalog.Count) % _catalog.Count);

    /// <summary>What the bar's left half needs: the menu button, the steppers, and a breadcrumb worth reading.</summary>
    private const double BarLeftWidth = 48 + 8 + 66 + 10 + 240 + 16;

    /// <summary>Below this the browser lies over the picture instead of taking a column from it.</summary>
    private const double DockedWidth = 900;

    /// <summary>
    /// Fits the shell to the window: the bar on one row or two, and the browser beside the picture or over it.
    ///
    /// Measured from this control rather than from the top level, which reports no width at all under
    /// Avalonia.Headless — and a rule that thinks every window is a phone is how the notes panel once went
    /// missing from every headless render.
    ///
    /// The bar asks the switches how wide they are rather than carrying a number: they are words, and a
    /// word is as wide as the font the platform found for it.
    /// </summary>
    private void Lay()
    {
        var width = Bounds.Width;
        if (width <= 0)
            return;

        _tools.Measure(Size.Infinity);
        var oneRow = width >= BarLeftWidth + _tools.DesiredSize.Width;

        Grid.SetRow(_tools, oneRow ? 0 : 1);
        Grid.SetColumn(_tools, oneRow ? 2 : 0);
        Grid.SetColumnSpan(_tools, oneRow ? 1 : 3);
        _tools.Margin = oneRow ? new Thickness(0, 0, 14, 0) : new Thickness(12, 0, 12, 8);

        // The rules divide one line of controls into groups. Once the line wraps, a rule lands at the end of
        // a line or the start of the next, dividing nothing from nothing, and the gaps say it better.
        var oneLine = oneRow || width - 24 >= _tools.DesiredSize.Width;
        foreach (var rule in _tools.Children.OfType<Border>())
            rule.IsVisible = oneLine;

        var docked = width >= DockedWidth;
        if (docked == _docked)
            return;

        _docked = docked;
        Grid.SetColumn(_stage, docked ? 1 : 0);
        Grid.SetColumnSpan(_stage, docked ? 1 : 2);

        // A narrow window opens with the browser shut, because over the picture it would cover the scene
        // before anybody asked for it. A wide one opens the way it was last left.
        var open = docked && DemoSettings.Browser;

        if (_menuToggle.IsChecked == open)
            ShowPane();
        else
            _menuToggle.IsChecked = open;
    }

    /// <summary>The menu button: open or shut the browser, and remember it where it is a preference.</summary>
    private void OnMenuToggled()
    {
        // Beside the picture, open or shut is how somebody likes the window. Over it, the browser is shut
        // after every pick, and remembering that would shut it on the desktop too.
        if (_docked == true)
            DemoSettings.Browser = _menuToggle.IsChecked == true;

        ShowPane();
    }

    private void ShowPane()
    {
        var open = _menuToggle.IsChecked == true;

        _pane.IsVisible = open;
        _scrim.IsVisible = open && _docked == false;

        // A hairline where the browser meets the picture. Over it, the scrim is the edge.
        _pane.BorderBrush = _docked == true ? (IBrush?)this.FindResource("Shell.Divider") : null;
        _pane.BorderThickness = new Thickness(0, 0, _docked == true ? 1 : 0, 0);
    }

    /// <summary>
    /// The story switch: remember it, and show the entry you are already on the other way.
    ///
    /// Keeping the selection is the whole point of one list. Somebody watching the colonnade who wants to
    /// see what the lighting scene looks like on its own should get exactly that, not be returned to the
    /// top — and somebody reading a scene file who wants to see where it lives should arrive at it in the
    /// building.
    /// </summary>
    private void OnStoryToggled()
    {
        DemoSettings.Story = _storyToggle.IsChecked == true;

        // Turning it on is asking to watch the film, so it goes to the top — and the browser goes with it,
        // because a bar reading "Showcase › Contact" over the opening shot is the film and the label
        // disagreeing about where you are. Turning it off keeps the selection, which is what the
        // paragraph above is about and is unchanged.
        if (_storyToggle.IsChecked == true)
        {
            _storyFromTop = true;

            // Want ignores the entry it already wants, so the case where the film was already on entry one
            // needs the rebuild asked for directly.
            if (_wanted == 0)
                Rebuild();
            else
                Want(0);

            return;
        }

        Rebuild();
    }

    /// <summary>
    /// The sound switch. Opens or closes the device on the film that is running.
    ///
    /// Closing rather than muting is what makes "off" mean the audio device is not open at all, which is
    /// the only version of off that is true on a laptop — a muted device still holds the output and still
    /// wakes its thread fifty times a second. That part was always right.
    ///
    /// What was wrong was the way it got there: this rebuilt the film, and the film is the most expensive
    /// build in the demo. Three thousand four hundred nodes, three glTF models and a starfield, measured at
    /// 215 ms in release and 880 ms in debug, on the UI thread, so the window stopped answering for the
    /// length of it — reported from the outside as the toolbar freezing for two or three seconds. And it
    /// restarted the film at the selected entry's cue, so hearing the room you were in moved you out of it.
    ///
    /// The switch is only enabled next to the film, so there is nothing to do when anything else is on
    /// screen: no other scene has a sound to open. See <see cref="StoryScene.Sound"/>.
    /// </summary>
    private void OnSoundToggled()
    {
        // The switch's own value, not the setting read back. AVA3D_SOUND wins over the settings file by
        // design — a measured run takes its configuration from its command line — and reading through it
        // here would mean that in a run started with the switch forced on, clicking the toolbar off turned
        // the sound off and immediately back on again. What somebody just clicked is not a setting to be
        // resolved; it is the answer.
        var on = _soundToggle.IsChecked == true;
        DemoSettings.Sound = on;

        if (_current is StoryScene film)
            film.Sound(on);
    }

    /// <summary>
    /// Turns the shadow pass off and on, on the scene that is already on screen.
    ///
    /// No rebuild. <see cref="Scene.ShadowsEnabled"/> is a property of the scene the renderer is already
    /// holding, and changing it ticks the version the control watches — so the next frame is drawn without
    /// the pass and the one after it with, and the frame time in the stats panel moves while somebody is
    /// looking at it. Rebuilding would work and would also throw away the turntable's angle, which is the
    /// one thing that has to stay still if the two pictures are to be compared.
    /// </summary>
    private void OnShadowsToggled()
    {
        // The switch's own value rather than the setting read back, for the reason spelled out in
        // OnSoundToggled: AVA3D_SHADOWS wins over the file, so resolving through the setting would make a
        // click in a forced-on run turn shadows off and straight back on.
        var on = _shadowsToggle.IsChecked == true;
        DemoSettings.Shadows = on;

        if (_currentScene is not null)
            _currentScene.ShadowsEnabled = on;
    }

    /// <summary>
    /// Builds the current entry again, when what it should build has changed rather than which entry it is.
    ///
    /// <see cref="Select"/> refuses to rebuild what is already shown, which is right — it is what stops
    /// the picker paying for a scene twice — so the way to ask for the same index again is to say that
    /// nothing is shown.
    /// </summary>
    private void Rebuild()
    {
        if (_wanted < 0)
            return;

        var index = _wanted;

        _shown = -1;
        _onScreen.Restart();
        Select(index);
    }

    /// <summary>
    /// Takes a selection from the picker or the steppers: acknowledges it now, builds it in a moment.
    ///
    /// Building a scene is a mesh or two, sometimes a procedurally generated texture, and a fresh upload
    /// of all of it — measured at 30 ms for Textures, 40 for Contact and 77 for Full PBR on this machine.
    /// That is one hitch and nobody minds one hitch. The problem was that walking the list with the
    /// arrows built every scene it passed <i>through</i>: stepping from the first to the last paid for
    /// all twenty-six, about a quarter of a second of building plus twenty-six rounds of uploading
    /// textures that were thrown away before they were ever drawn.
    ///
    /// So the title, the notes and the clock move immediately — that is what makes a click feel answered
    /// — and the build is posted once and re-pointed at whatever the latest selection is by the time it
    /// runs. Holding the arrow down now costs exactly one build: the scene you stopped on.
    /// </summary>
    private void Want(int index)
    {
        if (index < 0 || index >= _catalog.Count || index == _wanted)
            return;

        _wanted = index;
        _onScreen.Restart();

        OpenedScene = _catalog[index].Title;
        _prebuilder?.Focus(index);
        _topicName.Text = _browser.TopicOf(index)?.Title;
        _sceneName.Text = _catalog[index].Title;
        _browser.Show(index);
        _sceneTitle.Text = _catalog[index].Described.Summary;
        _sceneNotes.Text = Reflow(_catalog[index].Described.Notes);
        Dress(_catalog[index].Described.Look);

        // The first one is built on the spot. There is no popup to get out of the way of at start-up,
        // and an empty window while a posted job waits its turn is worse than the build.
        if (_shown < 0)
        {
            Select(index);
            return;
        }

        // A scene that is still being built is left to the prebuilder, which says when it is ready — see
        // StartPrebuilding. Until then the scene that was on screen keeps running rather than the window
        // stopping for the length of a build. The film is not prebuilt, and neither is anything in a run
        // without a prebuilder; those are built here as they always were.
        if (_prebuilder is not null && !Filmed(index) && !_prebuilder.IsReady(index))
            return;

        // Background is below the frame loop's own priority, which is the right way round — but only
        // because the loop leaves the queue empty. Measured with a probe posted at Input priority while
        // Contact ran at 120 fps: mean 0.0 ms, so nothing here is waiting behind rendering.
        Dispatcher.UIThread.Post(
            () => Select(_wanted), DispatcherPriority.Background);
    }

    /// <summary>Whether picking this entry builds the film rather than the scene on its own.</summary>
    private bool Filmed(int index) => _storyToggle.IsChecked == true && _catalog[index].Cue is not null;

    /// <summary>
    /// Starts building scenes ahead of the click. Every scene on a desktop; on a phone or in a browser tab
    /// only the two either side of the one on screen, because every scene at once is 83 MB and three
    /// seconds of a core those do not have to spare.
    /// </summary>
    private void StartPrebuilding()
    {
        if (_prebuilder is not null || DemoSettings.Measuring)
            return;

        var constrained = OperatingSystem.IsBrowser() || OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

        // A GPU of its own for the thumbnails is worth having on a desktop with a window. It is not worth a
        // device and a render thread per shell in the headless test host, where the thumbnails are never
        // looked at and the extra load made a timing test read stale counters.
        if (!constrained && Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)
            _offlineGpu ??= SceneRenderer.Create();
        _prebuilder = new ScenePrebuilder(DemoCatalog.Scenes, constrained ? 2 : DemoCatalog.Scenes.Count, _offlineGpu);
        _prebuilder.Focus(Math.Max(_wanted, 0));

        // Raised on the prebuilder's thread. The scene is only put on screen if it is still the one wanted
        // and nothing has put it there already.
        _prebuilder.Ready += index => Dispatcher.UIThread.Post(() =>
        {
            if (index == _wanted && index != _shown && !Filmed(index))
                Select(index);
        }, DispatcherPriority.Background);
    }

    private void StopPrebuilding()
    {
        _prebuilder?.Dispose();
        _prebuilder = null;
    }

    private void Select(int index)
    {
        if (index < 0 || index >= _catalog.Count || index == _shown)
            return;

        _shown = index;
        ClearHighlight();

        // A fresh instance, so a scene's animation state cannot survive being revisited — and, with the
        // story on, so that the film is rebuilt at the second this entry happens rather than played from
        // the start. Rebuilding rather than seeking a running film is the honest way round: the walk is a
        // pure function of time, so there is no state to wind forward, and building the rooms is boxes.
        //
        // An entry the film has not reached yet falls back to its own scene even with the story on. That
        // is the demo being half-built rather than a mode that half-works, and it goes away as the rooms
        // land — see Contents.
        var entry = _catalog[index];

        // Whatever was on screen is let go of before the next thing is built, not after. A scene holding
        // something that is still running — the film's audio device is the one — would otherwise overlap
        // with its own replacement for the length of a build. See DemoScene.Retire.
        if (_current is not null)
            _current.Retire();

        // From the top when the film is being entered, from this entry's cue when it is being navigated.
        //
        // Those are two different acts and the cue is only right for one of them. Picking a scene with the
        // story already on is asking where that scene lives in the building, and the answer is the second it
        // happens. Opening the demo, or turning the switch on, is asking to watch the film — and a film that
        // opens three quarters of the way through has given away the one thing it is built around, which in
        // this case is a reveal nine minutes in the making.
        //
        // It mattered most where it was least visible: the landing page frames the demo with ?scene=Contact,
        // so the public film opened on its own climax. A deep link into a moment is ?at= and always has been.
        //
        // A standalone scene comes off the prebuilder's shelf when there is one waiting, already built, and is
        // built here when there is not — the first scene at start-up, and every scene in a measured run.
        var prebuilt = false;

        if (_storyToggle.IsChecked == true && entry.Cue is { } cue)
            _current = new StoryScene(StoryAt ?? (_storyFromTop ? 0f : cue));
        else if (_prebuilder?.TryTake(index, out var ready, out var built) == true)
        {
            _current = ready;
            _currentScene = built;
            prebuilt = true;
        }
        else
            _current = entry.Standalone();

        // What the probe will print. The film is one scene wearing every room's name in turn, so it says so
        // rather than naming whichever room the clock happens to be in when the report is written.
        OpenedScene = _current is StoryScene
            ? $"the film · {entry.Title}"
            : entry.Title;

        _storyFromTop = false;

        // Only the film has a soundtrack, so the switch is dead next to a standalone scene. Disabled rather
        // than hidden: a control that vanishes when you change something else is a control people stop
        // trusting, and this one still shows what it will do when the story goes back on.
        _soundToggle.IsEnabled = _current is StoryScene;

        // And the scene browser is dead while the film is on.
        //
        // Picking used to jump the film to the entry's cue, which reads well written down and badly in use:
        // every one of those jumps rebuilds the building and throws away wherever the visitor had got to,
        // and there is nothing on screen that says so before it happens. The Story switch is the honest
        // control — turn the film off and the tree is a list of scenes again, which the browser says.
        //
        // The steppers go with it. They are the same selection by another route, and a control that still
        // works when the thing next to it does not is a control nobody trusts.
        var filming = _current is StoryScene;
        _browser.Filming = filming;
        _prevButton.IsEnabled = !filming;
        _nextButton.IsEnabled = !filming;

        if (!prebuilt)
            _currentScene = _current.Build();

        // Emptied before the next scene is asked, so a scene that wants no markers does not inherit the
        // last one's. See DemoScene.Overlay.
        _hud.Children.Clear();
        _current.Overlay(_hud);
        _view.Layers.Clear();
        _current.Layers(_view.Layers);

        // The caption goes back on last, so it is over whatever the scene painted.
        _view.Layers.Add(_captionBand);

        // The clock restarts on the next frame rather than now: `now` is the compositor's reading and
        // there is no honest way to take one from here.
        _haveStart = false;

        // Everything a scene did not ask for goes back to what a fresh Camera would have. Only about half
        // the scenes set a field of view or a clip range, so the other half inherit whatever the last one
        // left — and Contact leaves the worst of it: a near plane at 5 and a far plane three million out,
        // because its sun is nine hundred thousand units away. Wrap the tour from the film to Hello cube
        // and AutoFit puts the camera 4.6 units from a one-unit box that is not drawn nearer than 5, so
        // the front half is clipped off and the cube is seen from the inside. Roll is the same failure a
        // scene switch away: the film's shots leave it at up to forty degrees. So are the angles — a scene
        // that names none was being shown from wherever the last shot happened to end, which is why the
        // same cube looked different depending on which second of the film you left.
        //
        // This runs before Frame, so a scene that does name an angle still wins; a scene that does not
        // gets Camera's own 0.7 and 0.35, which is the three-quarter view it was written for. Reset here
        // rather than in each scene's Frame, because "the camera a scene is handed is the one the control
        // would have made" is a property of switching scenes, not something twenty-six scenes should each
        // have to remember.
        var camera = _view.Camera;
        camera.Yaw = CameraDefaults.Yaw;
        camera.Pitch = CameraDefaults.Pitch;
        camera.Roll = CameraDefaults.Roll;
        camera.FieldOfView = CameraDefaults.FieldOfView;
        camera.NearPlane = CameraDefaults.NearPlane;
        camera.FarPlane = CameraDefaults.FarPlane;

        // Angle first, then the scene: AutoFit runs when the first snapshot arrives and sets only the
        // target and distance, so a scene's chosen yaw and pitch survive being framed.
        _view.AutoFit = !_current.FramesItself;
        _current.Frame(_view.Camera);

        // AVA3D_BAKE=<yaw> takes the scene as it is and looks straight down at it, which is the one
        // camera no scene chooses for itself and the one a screen wants: a plan, with no perspective to
        // speak of and nothing standing out of the picture. It is how Assets/screen-*.png are made — see
        // Story.EngineRoom.Picture — and it is a switch rather than a tool because the scene, its lights
        // and its background are already right here, and only the camera is wrong.
        //
        // Eight degrees rather than an orthographic projection, which this control does not offer: at the
        // distance AutoFit then chooses, a component ten millimetres tall leans by about a pixel.
        if (Environment.GetEnvironmentVariable("AVA3D_BAKE")?.Split(',') is { Length: > 0 } bake)
        {
            _view.AutoFit = true;
            camera.Roll = 0f;

            if (bake.Length > 0 && float.TryParse(bake[0], out var yaw))
                camera.Yaw = yaw;

            camera.Pitch = bake.Length > 1 && float.TryParse(bake[1], out var pitch) ? pitch : -85f;

            if (bake.Length > 2 && float.TryParse(bake[2], out var fov))
                camera.FieldOfView = fov;
        }
        // Before the scene is handed over, so the first frame is already the one that was asked for rather
        // than one drawn with shadows and corrected on the next tick.
        _currentScene.ShadowsEnabled = _shadowsToggle.IsChecked == true;

        // Off only when a measured run asks, so that "culling moved no pixel" can be two captures from one
        // build rather than a comparison against a picture taken before it existed.
        _currentScene.FrustumCulling = DemoSettings.Culling;

        // Dead where there is nothing to switch. A scene with no casting light draws the same picture
        // either way, and a control that visibly does nothing is one people stop believing — the same
        // argument as the sound switch beside it, and disabled rather than hidden for the same reason.
        _shadowsToggle.IsEnabled = _currentScene.Lights.Any(light => light.CastsShadows);

        _view.Scene = _currentScene;
        _view.IsPickingEnabled = _current.WantsPicking;
        _view.InvalidateCamera();

        // The route's capture, keyed to the new scene's camera: the render thread runs ahead of the scene
        // message on a real compositor, and an arm without the pose photographs the old scene's last frame
        // instead of the new one's first. See StartRoute.
        if (_routeCapture is { } routeCapture)
        {
            _routeCapture = null;
            // The facade, because AVA3D_CAPTURE armed it in Program.cs and this is the same switch one
            // stop further along the route.
#pragma warning disable CS0618
            Ava3D.Diagnostics.FrameCapture.Next(routeCapture, _view.Camera);
#pragma warning restore CS0618
        }

        // The only interaction left in the demo, so the line only appears where there is one.
        _probe.Pick(_current.WantsPicking ? "Click an object" : null);

        _shownCaption = null;
        _captionBand.Reset();

        Animate(_current.Animates);
    }

    /// <summary>
    /// Puts the notes panel in the clothes this scene asked for.
    ///
    /// Style classes rather than colours set from here: the palettes belong in the XAML next to each
    /// other, where they can be compared, and this method's whole job is to know which one is on.
    /// </summary>
    private void Dress(SceneLook look)
    {
        _notesPanel.Classes.Set("blueprint", look == SceneLook.Blueprint);
        _notesPanel.Classes.Set("studio", look == SceneLook.Studio);
        _notesPanel.Classes.Set("cosmic", look == SceneLook.Cosmic);
    }

    /// <summary>
    /// Unwraps a scene's notes into paragraphs the TextBlock can wrap itself.
    ///
    /// The notes are raw string literals wrapped at a hundred columns for the benefit of whoever is reading
    /// the source, and those hard line breaks survive into the rendered text — where they collide with the
    /// TextBlock's own wrapping and produce a ragged left-hand column of orphans. Joining each paragraph back
    /// into one line and keeping only the blank-line breaks gives the layout something it can wrap properly.
    ///
    /// Lines that begin a list item or are visibly a table row are left alone: they are aligned on purpose.
    /// </summary>
    private static string Reflow(string notes)
    {
        var paragraphs = notes.Replace("\r\n", "\n").Split("\n\n");

        return string.Join("\n\n", paragraphs.Select(paragraph =>
        {
            var lines = paragraph.Split('\n').Select(l => l.TrimEnd()).ToList();

            // A paragraph where several lines carry an aligned em dash is a table, and reflowing it would
            // destroy the only thing making it readable.
            var aligned = lines.Count(l => l.Contains(" — ", StringComparison.Ordinal));
            if (aligned >= 2 || lines.Any(l => l.TrimStart().StartsWith("- ", StringComparison.Ordinal)))
                return string.Join("\n", lines);

            return string.Join(" ", lines.Select(l => l.Trim()).Where(l => l.Length > 0));
        }));
    }

    /// <summary>
    /// Starts or stops the automatic advance.
    ///
    /// One timer that ticks four times a second and asks whether the scene is done, rather than one
    /// alarm per scene set to go off at the right moment. Two reasons, and both of them are the same
    /// reason: the answer is allowed to change while the scene is on screen. It changes when the picker
    /// is open — a list that moves the selection out from under the pointer is worse than no automation
    /// at all — and it changes when a scene is still being built. An alarm cannot be asked to reconsider;
    /// a tick reconsiders every time.
    /// </summary>
    private void UpdateAuto()
    {
        if (_autoToggle.IsChecked != true)
        {
            _autoTimer?.Stop();
            _autoTimer = null;
            return;
        }

        if (_autoTimer != null)
            return;

        _autoTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => AutoTick());

        _autoTimer.Start();
    }

    /// <summary>
    /// Moves on when this scene has had its time.
    ///
    /// What "its time" means is the scene's own business, which is the point of
    /// <see cref="DemoScene.TourDuration"/>: nine seconds is enough to watch a turntable go round, and a
    /// scene with a script says how long its script is — Contact's is sixty-two, so Auto sits through the
    /// whole film and moves on as the sun comes back over the limb rather than cutting away mid-dogfight.
    /// </summary>
    private void AutoTick()
    {
        // Not while the engine picker is open or the browser is lying over the picture, and not while the
        // selection is still catching up with itself.
        //
        // Advancing builds a scene, which is tens of milliseconds on the thread that also delivers input —
        // and a list the viewer has opened is a list they are reading. The browser beside the picture does
        // not count: it is always open there, and a tour that never moved would be no tour.
        if (_current is null || _engineList.IsDropDownOpen || (_docked == false && _menuToggle.IsChecked == true) ||
            _wanted != _shown)
            return;

        // And never once the scene has been handed over.
        //
        // The film ends by giving the building to the visitor, and a tour that takes it back is a tour
        // interrupting the thing it was showing them. It did: forty-five seconds after the hand-over, or
        // forty-five seconds after they last touched a key, whichever came later — and standing still to
        // look at something is not a signal that you have finished.
        //
        // There is no timeout that is right here. Someone reading a console in the engine room and someone
        // who has walked away from the machine look identical from in here, and only one of those wants a
        // scene change. So the tour stops instead, which is what a tour does when the visitor takes over,
        // and Auto is a switch anybody can turn off if they want the scenes to keep moving.
        if (_current.WantsControl)
            return;

        if (_onScreen.Elapsed >= _current.TourDuration)
            Step(1);
    }

    /// <summary>
    /// Applies a picker selection.
    ///
    /// Four outcomes, and the difference between them is the whole reason this control is interesting.
    /// Software is a live switch and takes effect on the next frame; so is the GPU API this process
    /// already holds, because moving between the GPU and the CPU is the control's own decision. The
    /// <i>other</i> GPU API is not reachable from inside this process — Avalonia fixes that at
    /// AppBuilder time — so a desktop head offers to relaunch itself and every other head says so. And a
    /// backend this platform simply does not have says which platforms do.
    ///
    /// Every one of those four ends in something the reader can see. The last two used to end in nothing:
    /// selecting an unavailable backend set <see cref="Ava3DView.PreferredBackend"/> to something the
    /// control correctly ignored, so the picker moved, the picture did not, and nothing said why.
    ///
    /// All four are remembered, including the two that cannot take effect here. A renderer is not a
    /// per-session whim — somebody comparing Metal against OpenGL is doing it over an afternoon, and a
    /// picker that forgets on every launch makes them re-answer the question every time. Asking for one
    /// this machine does not have is still an answer worth keeping: it costs nothing, because a request
    /// for a GPU API the process does not hold leaves the picture exactly as it was, and it is undone by
    /// choosing something else. What it buys is a picker that shows what you chose rather than quietly
    /// dropping it, and a notice that keeps explaining why until you do choose something else.
    /// </summary>
    private void OnEngineSelected()
    {
        if (_suppressEngineChange || _engineList.SelectedItem is not EngineChoice choice)
            return;

        // Whatever was chosen is what was chosen. Saved before the outcome is worked out, because the two
        // outcomes that cannot take effect here are still answers: one of them relaunches into a process
        // that reads this on the way up, and the other is a request this machine cannot meet today.
        DemoSettings.Engine = choice.Kind;
        _view.SoftwareThreading = choice.Threading;
        _view.PreferredBackend = choice.Kind;

        switch (choice.Option?.Availability)
        {
            // Automatic, or a renderer this process can reach. Live, next frame.
            case null:
            case BackendAvailability.Active:
            case BackendAvailability.Available:
                Say(null);
                Notice(null);
                return;

            // Reachable, but not by this process. Asked rather than done: see AskToRestart.
            case BackendAvailability.RequiresRestart
                when EngineRelauncher.Current is { CanRelaunch: true } or { CanQuit: true }:
                Notice(choice.Option);
                AskToRestart(choice.Option);
                return;

            case BackendAvailability.RequiresRestart:
                Say(EngineRelauncher.Describe(choice.Kind, choice.Option));
                Notice(choice.Option);
                return;

            default:
                Say($"{choice.Option.Name} cannot run here — {choice.Option.Reason}.");
                Notice(choice.Option);
                return;
        }
    }

    /// <summary>
    /// Puts a line in the panel of numbers.
    ///
    /// This used to force the panel open, because it was the only place the demo said why a renderer you
    /// selected was not the one drawing, and a message written to a shut panel is the silence it was
    /// written to fix. <see cref="Notice"/> now carries that message on the picture, where somebody who
    /// closed the instruments still sees it — so this went back to being the log, and the log does not get
    /// to open panels the viewer shut.
    /// </summary>
    private void Say(string? text) => _probe.Note(text);

    /// <summary>
    /// Says on the picture that the engine being asked for is not the one drawing, and why. Null takes the
    /// message away.
    ///
    /// Two pieces of writing, and they are different jobs. The title is the sentence somebody would say
    /// out loud — "Metal can't be used on this platform" — and has to land from across the room. The
    /// reason underneath is the library's own, verbatim, and is there to be read once and answer the
    /// question for good. Neither is invented here: the reason comes from the backend catalogue, which is
    /// where the fact lives, and the half about restarting comes from the head, which is the only thing
    /// that knows whether restarting is something it can do.
    /// </summary>
    private void Notice(BackendOption? option)
    {
        _noticeOption = option;

        if (option is null)
        {
            _engineNotice.IsVisible = false;
            return;
        }

        _noticeTitle.Text = EngineRelauncher.Headline(option);
        _noticeReason.Text = $"Reason: {EngineRelauncher.Explain(option)}";
        _noticeAction.IsVisible = option.Availability == BackendAvailability.RequiresRestart &&
                                  EngineRelauncher.Current is { CanRelaunch: true };
        _engineNotice.IsVisible = true;
    }

    /// <summary>
    /// Asks whether to end this process to get <paramref name="option"/>'s renderer.
    ///
    /// Reached two ways — choosing a renderer that needs a restart, and pressing the notice's button when
    /// a remembered one did not take. Neither does anything on its own any more. The demo used to relaunch
    /// on the selection change itself, which is the shortest possible route from "I wonder what OpenGL
    /// looks like" to a window that is not there, and no amount of a replacement arriving a second later
    /// makes that a thing a drop-down should do.
    ///
    /// A head that can do neither — a browser tab, a phone — is left with the notice, which is the whole
    /// of what it can offer. Asking a question whose only honest answer is "nothing will happen" is worse
    /// than not asking.
    /// </summary>
    private void AskToRestart(BackendOption? option)
    {
        if (option is null || EngineRelauncher.Current is not ({ CanRelaunch: true } or { CanQuit: true }))
            return;

        _askOption = option;
        ShowAsk(option, failure: null);
    }

    /// <summary>Puts the question on screen, in whichever of its two shapes this head can honour.</summary>
    private void ShowAsk(BackendOption option, string? failure)
    {
        var (question, detail, yes) = EngineRelauncher.Ask(option, failure);

        _askCloses = failure is not null || EngineRelauncher.Current is not { CanRelaunch: true };
        _restartQuestion.Text = question;
        _restartDetail.Text = detail;
        _restartYes.Content = yes;
        _restartAsk.IsVisible = true;

        // So the answer is a keystroke as well as a click, and so Escape has somewhere to bubble from.
        _restartYes.Focus();
    }

    /// <summary>
    /// Yes: start the replacement and go, or — when there is no replacement to be had — just go.
    ///
    /// The choice is written again here as well as when the picker moved, because this is the line the
    /// replacement reads on its way up and it is worth being certain of. The relauncher also puts it in
    /// the environment, so a restart lands on the renderer that was asked for even on a machine where the
    /// settings file cannot be written.
    /// </summary>
    private void ConfirmRestart()
    {
        if (_askOption is not { } option || EngineRelauncher.Current is not { } host)
        {
            CloseAsk();
            return;
        }

        DemoSettings.Engine = option.Kind;

        if (!_askCloses && host.CanRelaunch)
        {
            Say($"Restarting for {option.Kind}…");

            if (host.Relaunch(option.Kind, out var failure))
                return;

            // Nothing started, and this window is still here. Ask the question that is left rather than
            // closing on the strength of a button that promised something else.
            Say($"Could not restart: {failure}");
            ShowAsk(option, failure ?? "the replacement could not be started");
            return;
        }

        if (host.CanQuit)
            host.Quit();
    }

    /// <summary>Not now. The notice stays behind it, still saying which renderer is not the one drawing.</summary>
    private void CloseAsk()
    {
        _restartAsk.IsVisible = false;
        _askOption = null;
    }

    /// <summary>Escape answers the confirmation, and only the confirmation.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_restartAsk.IsVisible && e.Key == Key.Escape)
        {
            CloseAsk();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    /// <summary>
    /// Turns the viewer's controls on and off as the scene asks for them.
    ///
    /// Three things at once, and the third is the one that is easy to forget: the view's orbit, the two
    /// step buttons, and the steering itself, which has to be zeroed on the way out. A scene that takes the
    /// controls back while a key is down would otherwise be handed a direction for ever, by a key nobody is
    /// pressing any more.
    ///
    /// The demo turns orbit off for every other scene on purpose — see where it does, in the constructor —
    /// so this is the one place in the application that turns it back on, and it does it for exactly as
    /// long as somebody has been given something to look around.
    /// </summary>
    private void HandOver(bool wanted)
    {
        if (wanted == _handedOver)
            return;

        _handedOver = wanted;

        _view.IsOrbitEnabled = wanted;
        _stepPad.IsVisible = wanted;

        // And the caption gets out of their way. Both live at the bottom of the window and both are pinned
        // to it, so the two circles landed on top of the last word of every line the film says — which is
        // the one moment in the demo where the caption is an instruction about those very buttons. So the band
        // keeps clear of the right-hand hundred and fifty, the pad's own width plus its margin, while the pad
        // is up.
        _captionBand.Inset = wanted ? 150 : 0;
        _captionBand.Invalidate();

        _walking.Clear();
        _keys = Vector2.Zero;
        _taps = Vector2.Zero;
        _current.Steer(Vector2.Zero);
    }

    /// <summary>
    /// W A S D and the arrows, held.
    ///
    /// Bound on the top level rather than on this control, and tunnelling rather than bubbling, because a
    /// key press has to reach the walk whatever happens to have the focus — and in this demo that is
    /// usually the scene browser, whose tree eats the arrows to change its selection. The keys are only taken
    /// while a scene has handed the viewer the controls, so the search box can still be typed into the rest
    /// of the time.
    /// </summary>
    private void OnWalkKey(object? sender, KeyEventArgs e)
    {
        if (!_handedOver)
            return;

        switch (e.Key)
        {
            case Key.W or Key.Up or Key.S or Key.Down or Key.A or Key.Left or Key.D or Key.Right:
                break;

            default:
                return;
        }

        if (e.RoutedEvent == KeyDownEvent)
            _walking.Add(e.Key);
        else
            _walking.Remove(e.Key);

        // Recomputed from the whole set rather than written a component at a time, so that holding two
        // keys on one axis cancels and releasing one of them leaves the other still walking — which is
        // what every pair of opposed keys anybody has ever held down does.
        _keys = new Vector2(
            Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left),
            Axis(Key.W, Key.Up) - Axis(Key.S, Key.Down));

        e.Handled = true;
        Steer();

        return;

        float Axis(Key one, Key other) => _walking.Contains(one) || _walking.Contains(other) ? 1f : 0f;
    }

    /// <summary>
    /// Points the walk keys at this view's top level, moving them if it has changed.
    ///
    /// Guarded rather than run blind because <c>AttachedToVisualTree</c> fires again on every re-parent,
    /// and what used to be here registered a fresh set of handlers each time: <see cref="OnWalkKey"/> ran
    /// once per attach per key event, and the top level held a reference to this view for each cycle. The
    /// handlers are named methods for the same reason — a lambda cannot be handed back to
    /// <c>RemoveHandler</c>, so the old ones could not have been removed even deliberately.
    /// </summary>
    private void AttachWalkKeys()
    {
        var top = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(top, _walkTop))
            return;

        DetachWalkKeys();

        if (top is null)
            return;

        _walkTop = top;

        // The walk keys, taken at the top level and on the way down. See OnWalkKey.
        top.AddHandler(KeyDownEvent, OnWalkKey, RoutingStrategies.Tunnel);
        top.AddHandler(KeyUpEvent, OnWalkKey, RoutingStrategies.Tunnel);

        // And let go of everything the moment this window stops being the one the keyboard is talking to.
        // A key-up is only ever delivered to whoever had the focus when it happened, so a window that
        // loses the focus mid-stride never hears the release — and what that looks like is a visitor
        // walking into a wall and unable to stop. See Release.
        top.LostFocus += OnWalkLostFocus;

        if (top is Window window)
            window.Deactivated += OnWalkDeactivated;
    }

    /// <summary>Lets go of the top level the walk keys were taken from.</summary>
    private void DetachWalkKeys()
    {
        if (_walkTop is null)
            return;

        _walkTop.RemoveHandler(KeyDownEvent, OnWalkKey);
        _walkTop.RemoveHandler(KeyUpEvent, OnWalkKey);
        _walkTop.LostFocus -= OnWalkLostFocus;

        if (_walkTop is Window window)
            window.Deactivated -= OnWalkDeactivated;

        _walkTop = null;
    }

    private void OnWalkLostFocus(object? sender, RoutedEventArgs e) => Release();

    private void OnWalkDeactivated(object? sender, EventArgs e) => Release();

    /// <summary>
    /// Let go of every key, because the window is no longer the one hearing them.
    ///
    /// It is called on lost focus and on the window being deactivated, and both are the same event as far
    /// as the keyboard is concerned: something else is about to receive the key-up that this control is
    /// waiting for. Missing it is the difference between a walk that stops and a walk that does not.
    ///
    /// The pointer leaving the window used to call it too, and that was wrong. The mouse is not what is
    /// being read — a visitor walking with W held down and the pointer nudged over a window edge, onto a
    /// second monitor or across a popup keeps the keyboard the whole time, and stopping there strands the
    /// walk mid-stride with the key still down and no key-down left to come to restart it.
    /// </summary>
    private void Release()
    {
        if (_walking.Count == 0 && _keys == Vector2.Zero)
            return;

        _walking.Clear();
        _keys = Vector2.Zero;

        Steer();
    }

    /// <summary>Press and hold on one of the two step buttons.</summary>
    private void OnStep(Border button, float forward)
    {
        button.PointerPressed += (_, e) =>
        {
            _taps.Y = forward;
            e.Pointer.Capture(button);
            Steer();
        };

        // Capture-lost as well as release, because a pointer dragged off the button or taken away by the
        // system never raises one — and a step that cannot be stopped is worse than one that never starts.
        button.PointerReleased += (_, _) =>
        {
            _taps.Y = 0f;
            Steer();
        };

        button.PointerCaptureLost += (_, _) =>
        {
            _taps.Y = 0f;
            Steer();
        };
    }

    private void Steer()
    {
        var move = _keys + _taps;

        _current.Steer(new Vector2(
            Math.Clamp(move.X, -1f, 1f),
            Math.Clamp(move.Y, -1f, 1f)));
    }

    /// <summary>
    /// Says something when the renderer that is drawing is not the one that was asked for.
    ///
    /// Which now happens without anybody touching the picker, because the choice is remembered: a settings
    /// file written on a Mac and opened on a Windows machine asks for Metal, a browser tab can be asked
    /// for a renderer the page was never given, and a GPU context that fails to come up leaves a perfectly
    /// good picture drawn by something other than what was requested. Every one of those used to arrive as
    /// silence — the scene drew, the picker said Metal, and Metal was not what drew it.
    ///
    /// Automatic cannot be wrong, by definition: it is the absence of a request.
    /// </summary>
    private void CheckPreference(RenderInfo info)
    {
        if (info.PreferredBackend == RenderBackendKind.Automatic ||
            info.PreferredBackend == info.ActiveBackend)
        {
            Notice(null);
            return;
        }

        if (info.AvailableBackends.FirstOrDefault(o => o.Kind == info.PreferredBackend) is { } option)
            Notice(option);
    }

    /// <summary>
    /// One row of the engine picker. <c>Option</c> is null for the Automatic entry.
    ///
    /// <c>Threading</c> is what makes the CPU renderer two rows instead of one. It is not a second backend —
    /// it is the same renderer with its vertex pass held to a single core — but it belongs in this list
    /// rather than in a settings panel, because the only way to understand what it does is to switch between
    /// them and watch the counter.
    /// </summary>
    private sealed record EngineChoice(
        RenderBackendKind Kind, string Label, BackendOption? Option, bool Threading = true)
    {
        public override string ToString() => Label;
    }

    /// <summary>
    /// Fills the picker: Automatic, then every renderer the library has, named and nothing else.
    ///
    /// The names used to carry their state — "Metal — running", "OpenGL — restarts the demo", "Metal — not
    /// here" — which put four different sentences in a box 215 points wide and made the list read like a
    /// status report you had to parse rather than a set of things you could choose. It is a list of
    /// renderers. Which one is drawing is the one that is selected, and the two cases where that is not the
    /// answer say so on the picture, in a sentence, with room to explain themselves.
    ///
    /// Every renderer on every platform, whether or not this one can run it: a picker that hides Metal on
    /// Windows invites the question of whether Metal exists, and one that shows it and answers when you
    /// choose it ends the question.
    ///
    /// The browser is the exception, and the reason is that the answer there is not actionable. On a
    /// desktop "not in this process" is an invitation — the demo offers to relaunch, and relaunching gets
    /// you the renderer. A tab cannot be relaunched into Metal at any point in the future by anybody, so
    /// offering the choice only to refuse it is a dead end dressed as a control. Anything the library
    /// reports as <see cref="BackendAvailability.Unavailable"/> is therefore left out here. What the page
    /// can actually run — WebGL 2, and the CPU renderer that needs no GPU at all — is the whole list.
    /// </summary>
    private void RebuildEngineList(RenderInfo info)
    {
        var choices = new List<EngineChoice>
        {
            new(RenderBackendKind.Automatic, "Automatic", null)
        };

        foreach (var option in info.AvailableBackends)
        {
            if (OperatingSystem.IsBrowser() && option.Availability == BackendAvailability.Unavailable)
                continue;

            // The CPU renderer is named by how many cores it is being given, because that is the only thing
            // about it anyone here is choosing between: CPU (×16) and CPU (×1) are one renderer with its
            // vertex pass shared or held to a single core. The count is whatever the runtime is offered —
            // the machine's on the desktop, the browser's in a tab, and those differ: Safari clamps it to
            // eight where Chrome hands over all sixteen. So the label is also the answer to what "all
            // cores" means here, which is the number the frame rate beside it has to be read against.
            //
            // One row where there is one core, because two rows would then be the same renderer under two
            // names. A browser tab used to be that case and no longer is: the head is published for
            // threads and its page arranges the isolation they need, so the choice is offered there too —
            // and it is the platform where the gap between the two rows is widest, because a WebAssembly
            // tab has no other way to use a second core at all.
            if (option.Kind == RenderBackendKind.Software && Environment.ProcessorCount > 1)
            {
                choices.Add(new EngineChoice(option.Kind, $"CPU (×{Environment.ProcessorCount})", option));
                choices.Add(new EngineChoice(option.Kind, "CPU (×1)", option, Threading: false));
                continue;
            }

            choices.Add(new EngineChoice(
                option.Kind,
                option.Kind == RenderBackendKind.Software ? "CPU (×1)" : option.Name,
                option));
        }

        _suppressEngineChange = true;
        try
        {
            _engineList.ItemsSource = choices;
            var wanted = info.PreferredBackend;
            var threading = _view.SoftwareThreading;

            // Both halves, then the kind alone. The second is not dead code: a single-core host lists one
            // CPU row and it is the shared one, so a process started with AVA3D_THREADS=0 there matches no
            // row on the first test — and falling back to Automatic would be the picker lying about which
            // renderer is drawing.
            var index = choices.FindIndex(c => c.Kind == wanted && c.Threading == threading);
            if (index < 0)
                index = choices.FindIndex(c => c.Kind == wanted);

            _engineList.SelectedIndex = Math.Max(0, index);
        }
        finally
        {
            _suppressEngineChange = false;
        }
    }

    private void OnPicked(object? sender, PickEventArgs e)
    {
        // A scene that knows what its objects mean gets the click first, and if it takes it the shell
        // does nothing at all — no tint of its own to undo, and its answer goes in the caption rather
        // than in the diagnostics line. See DemoScene.Picked for why the shell's default is not enough
        // for a model whose components are several nodes each.
        if (_current.Picked(_currentScene, e.Result))
            return;

        ClearHighlight();

        if (e.Result is not { } hit)
        {
            _probe.Pick("clicked nothing");
            return;
        }

        // Give the picked node its own material, so the highlight cannot leak to siblings sharing one.
        _highlighted = hit.Node;
        _originalMaterial = hit.Node.Material;

        var highlight = _originalMaterial.Clone();
        highlight.BaseColor = new Vector4(1f, 0.55f, 0.15f, 1f);
        highlight.EmissiveColor = new Vector3(0.20f, 0.07f, 0f);
        hit.Node.Material = highlight;

        _probe.Pick(
            $"{hit.Node.Name ?? "node"} · triangle {hit.TriangleIndex} · " +
            $"{hit.Distance:F2} away at ({hit.WorldPosition.X:F2}, {hit.WorldPosition.Y:F2}, {hit.WorldPosition.Z:F2})");
    }

    private void ClearHighlight()
    {
        if (_highlighted != null && _originalMaterial != null)
            _highlighted.Material = _originalMaterial;

        _highlighted = null;
        _originalMaterial = null;
    }

    private void ShowInfo(RenderInfo info)
    {
        LastInfo = info;
        _probe.Show(info);

        // The list depends on what the platform handed back, which is only known once a frame has been
        // drawn — so it is built from the first RenderInfo rather than in the constructor, and rebuilt
        // whenever what is running changes. That last part matters: dropping to the CPU and coming back
        // is a live decision, and a picker still marking OpenGL as "running" while Skia draws is lying.
        if (info.AvailableBackends.Count > 0 && info.ActiveBackend != _listedActive)
        {
            _listedActive = info.ActiveBackend;
            RebuildEngineList(info);
            CheckPreference(info);
        }
    }
}
