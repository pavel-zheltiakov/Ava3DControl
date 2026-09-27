namespace Ava3D.Demo.Scenes;

/// <summary>
/// One topic in the scene browser: a name, an icon, and the scenes that belong under it.
/// </summary>
/// <param name="Title">What the browser shows for the group.</param>
/// <param name="Icon">The key of the group's icon geometry in <c>Views/Shell.axaml</c>.</param>
/// <param name="Scenes">The group's scenes, in the order they build on each other.</param>
public sealed record SceneGroup(string Title, string Icon, IReadOnlyList<Func<DemoScene>> Scenes);

/// <summary>
/// Every scene, by topic.
///
/// Grouped because a flat list stopped working somewhere past thirty: sixty names in one drop-down is a
/// list you scroll rather than read, and the scene you want is the one you cannot find. A topic is how
/// somebody arrives — "how do shadows work here", not "what is scene thirty-seven" — so the browser is a
/// tree of topics, and within each topic the scenes run in the order they build on each other.
///
/// Each scene shows exactly one feature, with it on and off in the same frame wherever that is possible.
/// A scene that demonstrates six things demonstrates none of them.
///
/// <see cref="Scenes"/> is the same list flattened, and it is the order everything else uses: the
/// numbers <c>AVA3D_SCENE</c> accepts, the steppers, and the tour. So the tree, the arrows and Auto can
/// never disagree about what comes next.
///
/// Factories rather than instances, because a scene is rebuilt from scratch each time it is selected. That
/// keeps every scene's state its own and means the tour can run for an hour without accumulating anything.
/// </summary>
public static class DemoCatalog
{
    public static IReadOnlyList<SceneGroup> Groups { get; } =
    [
        new("Getting started", "Icon.Cube",
        [
            () => new HelloCubeScene(),
            () => new PrimitivesScene(),
            () => new TransformsScene(),
            () => new FlatShadingScene(),
            () => new VertexColorScene(),
            () => new CullingScene()
        ]),

        new("Materials", "Icon.Sphere",
        [
            () => new MaterialsScene(),
            () => new MaterialLibraryScene(),
            () => new PbrChartScene(),
            () => new PbrShowcaseScene(),
            () => new PbrCalibrationScene(),
            () => new ToonScene(),
            () => new MatcapScene(),
            () => new UnlitScene(),
            () => new RimScene()
        ]),

        new("Lights", "Icon.Sun",
        [
            () => new LightingScene(),
            () => new LightTypesScene(),
            () => new EnvironmentScene(),
            () => new CapturedReflectionsScene(),
            () => new LampTreeScene(),
            () => new SpotlightScene(),
            () => new FogScene(),
            () => new BloomScene()
        ]),

        new("Shadows", "Icon.Shadow",
        [
            () => new ShadowsScene(),
            () => new ShadowEdgesScene(),
            () => new ShadowProbeScene(),
            () => new ClockTowerScene()
        ]),

        new("Textures", "Icon.Grid",
        [
            () => new TexturesScene(),
            () => new PixelTextureScene(),
            () => new TextureKitScene(),
            () => new UvTransformScene(),
            () => new UvVariationScene(),
            () => new ProjectionScene()
        ]),

        new("Surface detail", "Icon.Bumps",
        [
            () => new NormalMappingScene(),
            () => new BumpScene(),
            () => new DetailScene()
        ]),

        new("Live textures", "Icon.Screen",
        [
            () => new ScreensScene(),
            () => new RenderToTextureScene(),
            () => new Arcade.GrassBricksScene(),
            () => new Arcade.CoinMazeScene(),
            () => new Arcade.RunnerScene(),
            () => new Arcade.BlocksScene()
        ]),

        new("Sprites, lines and points", "Icon.Polyline",
        [
            () => new SpritesScene(),
            () => new LinesScene(),
            () => new PointsScene(),
            () => new DepthBiasScene(),
            () => new BlendingScene(),
            () => new SoftParticlesScene()
        ]),

        new("Interaction", "Icon.Pointer",
        [
            () => new PickingScene(),
            () => new HudScene(),
            () => new PaintedHudScene()
        ]),

        new("Animation", "Icon.Play",
        [
            () => new AnimationScene(),
#if !AVA3D_FROM_PACKAGE
            // Skeletal animation is newer than the published package this file is also built against.
            () => new RiggedScene(),
            () => new GalleryScene()
#endif
        ]),

        new("Models and scale", "Icon.Layers",
        [
            () => new GltfScene(),
            () => new ModelScene(),
            () => new InstancingScene(),
            () => new StressScene(),
            () => new MotherboardScene()
        ]),

        // One model looked at four ways. See Board/.
        new("Circuit board", "Icon.Chip",
        [
            () => new Board.InspectorScene(),
            () => new Board.IndicatorsScene(),
            () => new Board.DraftsmanScene(),
            () => new Board.WireframeScene()
        ]),

        new("Showcase", "Icon.Star",
        [
            () => new Contact.ContactScene()
        ])
    ];

    /// <summary>Every scene, group after group. See the class remarks for why this order is the one.</summary>
    public static IReadOnlyList<Func<DemoScene>> Scenes { get; } = [.. Groups.SelectMany(g => g.Scenes)];

    /// <summary>Titles and summaries without building anything, for the list.</summary>
    public static IReadOnlyList<DemoScene> Describe() => [.. Scenes.Select(f => f())];
}
