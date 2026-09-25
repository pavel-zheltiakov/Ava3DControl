using System.Numerics;
using Avalonia.Media;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// What a shadow's edge does to a surface that should read as evenly lit: two dark screens under a
/// console's hood, one receiving the hood's shadow and one that opts out, while the edge's softness steps
/// through its range.
/// </summary>
public sealed class ShadowEdgesScene : DemoScene
{
    private static readonly float[] Softness = [0f, 1f, 2f, 3f];
    private int _phase = -1;

    public override string Title => "Shadow edges";

    public override string Summary => "A shadow that softens, and a screen that shadows do not fall on";

    public override string Notes =>
        """
        A console with a hood over two dead screens, lit from above and in front, so the hood's shadow ends
        halfway down each screen as a straight bar: the picture a cockpit gives when its screens are off.

        The left screen receives it. The right one has ReceivesShadows = false on its MeshNode, and is lit as
        if the hood were not there. That is the fix for anything that should read as evenly lit, such as a
        screen, a pane of glass or a decal, and it costs nothing: the shader skips the shadow for that
        surface.

        Scene.ShadowSoftness steps through 0, 1, 2 and 3 underneath. It is the spacing of the nine samples every
        renderer takes around each point, in texels of the map: 0 is a hard staircase, 1 is the default,
        2 is a band, and at 3 the samples start to show as steps, which is where a finer map is the better
        answer. The map here is 512 on purpose, so the edge is coarse enough to see.
        """;

    public override void Stage(Scene scene)
    {
        scene.Background = Color.FromRgb(14, 16, 22);
        scene.Light.Direction = Vector3.Normalize(new Vector3(0.18f, -0.8f, -0.64f));
        scene.Light.Intensity = 2.4f;
        scene.Light.Ambient = 0.06f;
        scene.Light.CastsShadows = true;
        scene.ShadowMapSize = 512;
        scene.Environment = EnvironmentLight.Studio(0.25f);
    }

    public override Node BuildSubject()
    {
        var root = new Node { Name = "console" };

        root.Children.Add(new MeshNode(Primitives.Box(3.2f, 0.1f, 1.6f), Material.FromColor(0.32f, 0.33f, 0.36f))
        {
            Position = new Vector3(0f, -0.05f, -0.4f)
        });

        // The hood: a slab over the screens, whose front edge throws the bar.
        root.Children.Add(new MeshNode(Primitives.Box(3.0f, 0.08f, 0.3f), Material.FromColor(0.40f, 0.42f, 0.46f))
        {
            Position = new Vector3(0f, 1.4f, -0.45f),
            RotationDegrees = new Vector3(0f, 0f, 3f)
        });

        // Two dead screens, the same in every way but the one flag.
        var glass = new Material { BaseColor = new Vector4(0.06f, 0.07f, 0.09f, 1f), Roughness = 0.25f, Metallic = 0f };
        root.Children.Add(new MeshNode(Primitives.Box(1.2f, 0.8f, 0.04f), glass) { Position = new Vector3(-0.72f, 0.6f, -1f) });
        root.Children.Add(new MeshNode(Primitives.Box(1.2f, 0.8f, 0.04f), glass)
        {
            Position = new Vector3(0.72f, 0.6f, -1f),
            ReceivesShadows = false
        });

        return root;
    }

    public override bool Animates => true;

    public override string? Caption => _phase < 0
        ? null
        : $"ShadowSoftness = {Softness[_phase]:0}; the left screen receives the hood's shadow, the right one has ReceivesShadows = false";

    public override void Update(Scene scene, double elapsed)
    {
        var phase = (int)(elapsed / 3.0) % Softness.Length;
        if (phase == _phase)
            return;

        _phase = phase;
        scene.ShadowSoftness = Softness[phase];
    }
}
