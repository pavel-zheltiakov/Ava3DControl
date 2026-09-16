using Ava3D;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace Ava3D.Demo.Engine;

/// <summary>
/// A <see cref="SceneRenderer"/> any scene can borrow for work that needs a renderer but not a window —
/// today, only <see cref="EnvironmentProbe.CaptureAsync"/>.
///
/// Built once, lazily, and kept for the life of the process: a capture is cheap enough that a fresh device
/// per call would cost more than the six faces it renders. The preference is the same guard
/// <see cref="Ava3D.Demo.Views.MainView"/> uses for its own offline renderer — a GPU is worth having on
/// the desktop shell, where there is a window and somebody is looking at the frame rate; everywhere else
/// (the browser, a headless test host) it asks for the software renderer directly rather than paying for a
/// GPU device that <see cref="SceneRenderer.Create"/> would only fall back from anyway.
/// </summary>
internal static class OffscreenRenderers
{
    private static SceneRenderer? _shared;

    public static SceneRenderer Shared => _shared ??= SceneRenderer.Create(
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
            ? RendererPreference.Gpu
            : RendererPreference.Software);
}
