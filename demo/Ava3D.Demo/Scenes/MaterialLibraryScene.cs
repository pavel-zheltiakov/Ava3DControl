using System.Numerics;
using Ava3D.Demo.Textures;
using Ava3D.Materials;

namespace Ava3D.Demo.Scenes;

/// <summary>
/// The material library, a class at a time: eight samples of each, every one a single line of recipe, and a
/// last page of the ageing every class shares.
/// </summary>
public sealed class MaterialLibraryScene : DemoScene
{
    private const double PageSeconds = 5.0;

    private static readonly (string Title, MaterialRecipe[] Samples)[] Pages =
    [
        ("Metals", [Metal.Gold, Metal.Silver, Metal.Copper, Metal.Bronze, Metal.Brass, Metal.Steel, Metal.Aluminium, Metal.Titanium]),
        ("Worked metal",
        [
            Metal.Chrome, Metal.StainlessSteel, Metal.Zinc, Metal.Iron,
            Metal.Steel with { Pattern = MetalPattern.Plate, Name = "Plate" },
            Metal.Steel with { Pattern = MetalPattern.Tread, Name = "Tread plate" },
            Metal.Aluminium with { Pattern = MetalPattern.Perforated, Name = "Perforated" },
            Metal.Steel with { Finish = MetalFinish.Hammered, Name = "Hammered" }
        ]),
        ("Paint",
        [
            Paint.Enamel, Paint.Satin, Paint.Matte, Paint.Hammerite, Paint.Hazard,
            Paint.Enamel with { Chipping = 0.55f, Name = "Chipped enamel" },
            Paint.Matte with { Dirt = 0.6f, Name = "Dirty matte" },
            Paint.Satin with { Colour = new(0.02f, 0.1f, 0.25f), Wear = 0.7f, Name = "Worn blue" }
        ]),
        ("Stone",
        [
            Stone.Granite, Stone.CarraraMarble, Stone.BlackMarble, Stone.Slate,
            Stone.Sandstone with { Pattern = StonePattern.Blocks, Name = "Sandstone blocks" },
            Stone.Limestone with { Pattern = StonePattern.Tiles, Name = "Limestone tiles" },
            Stone.Basalt, Stone.Travertine
        ]),
        ("Wood", [Wood.Oak, Wood.Walnut, Wood.Pine, Wood.Maple, Wood.Cherry, Wood.Mahogany, Wood.Ebony, Wood.Birch]),
        ("Plastic and rubber",
        [
            Plastic.Abs, Plastic.Acrylic, Plastic.Nylon, Plastic.Rubberised,
            Plastic.CarbonFibre, Plastic.Fibreglass, Rubber.Black, Rubber.StuddedMat
        ]),
        ("Fabric and leather",
        [
            Fabric.Canvas, Fabric.Denim, Fabric.Felt, Fabric.Wool,
            Fabric.Linen, Fabric.Quilted, Leather.Aniline, Leather.Suede
        ]),
        ("Ceramic and concrete",
        [
            Ceramic.Porcelain, Ceramic.GlazedTile, Ceramic.Terracotta, Ceramic.Crackle,
            Concrete.Cast, Concrete.Plaster, Concrete.Stucco, Concrete.Screed
        ]),
        ("Glass", [Glass.Clear, Glass.Frosted, Glass.Tinted, Glass.Etched, Glass.Reeded]),
        ("Age",
        [
            Metal.Steel with { Oxidation = 0.3f, Name = "Oxidation 0.3" },
            Metal.Steel with { Oxidation = 0.7f, Name = "Oxidation 0.7" },
            Metal.Copper with { Oxidation = 0.7f, Name = "Patina 0.7" },
            Metal.Silver with { Oxidation = 0.8f, Name = "Tarnish 0.8" },
            Paint.Enamel with { Dirt = 0.7f, Name = "Dirt 0.7" },
            Paint.Enamel with { Wear = 0.8f, Name = "Wear 0.8" },
            Paint.Enamel with { Wetness = 0.8f, Name = "Wetness 0.8" },
            Paint.Enamel with { Burn = 0.7f, Name = "Burn 0.7" }
        ])
    ];

    private readonly MeshNode[] _samples = new MeshNode[8];
    private int _page = -1;

    public override string Title => "Material library";

    public override string Summary => "Metal, stone, wood and eight more classes, each one line of recipe";

    public override string Notes =>
        """
        Every sample here is one line: a preset from Ava3D.Materials, sometimes with a `with` changing one
        number — Metal.Steel with { Pattern = MetalPattern.Tread }, Paint.Enamel with { Chipping = 0.55f }.

        Eleven classes, each a single generator whose settings are the class's physical properties: a metal's
        measured reflectance, finish and oxide; a wood's early and late colours and its finish; a stone's
        kind and pattern. Gold and copper are the same program with different numbers. On top of every class
        sits the same ageing: dirt, wear, wetness and burn, the last page.

        The maps are baked on the GPU the first time a recipe is used — a millisecond or two each — and
        shared by every surface that uses the same recipe. Each page swaps in new materials, so watch for the
        detail landing a moment after the page turns: until then a sample shows its recipe's average colour,
        roughness and metalness, which is why it never flashes white.

        On the CPU renderer the same maps are baked by the same program on the processor instead.
        """;

    public override SceneLook Look => SceneLook.Studio;

    /// <summary>
    /// The neutral stage, lit by a studio photographed rather than a two-colour sky: a metal is nothing but
    /// its reflection, and a gold that reflects an even grey reads as yellow paint.
    /// </summary>
    public override void Stage(Scene scene)
    {
        Staging.Neutral(scene);
        scene.Environment = EnvironmentLight.FromTexture(Environments.Studio(), 1.15f);
    }

    public override Node BuildSubject()
    {
        var shelf = new Node { Name = "library" };
        var sphere = Primitives.Sphere(0.4f, 64, 48);

        for (var i = 0; i < _samples.Length; i++)
        {
            var column = i % 4;
            var row = i / 4;
            _samples[i] = new MeshNode(sphere, new Material())
            {
                Name = $"sample {i}",
                Position = new Vector3((column - 1.5f) * 1.0f, -0.6f + (1 - row) * 1.0f, 0f)
            };
            shelf.Children.Add(_samples[i]);
        }

        Show(0);
        return shelf;
    }

    public override bool Animates => true;

    public override string? Caption
    {
        get
        {
            if (_page < 0)
                return null;

            var (title, samples) = Pages[_page];
            return $"{title}: {string.Join(" · ", samples.Select(s => s.Name))}";
        }
    }

    public override void Update(Scene scene, double elapsed)
    {
        var page = (int)(elapsed / PageSeconds) % Pages.Length;
        if (page != _page)
            Show(page);
    }

    private void Show(int page)
    {
        _page = page;
        var samples = Pages[page].Samples;

        for (var i = 0; i < _samples.Length; i++)
        {
            var node = _samples[i];
            node.IsVisible = i < samples.Length;
            if (i < samples.Length)
                // Tiles of 40 cm, so a plate's rivets and a floor's planks are the size they would be on a sphere
                // this big; and a different placing for each sample so two of one class never look like copies.
                node.Material = samples[i] with { TileMetres = 0.4f, Variation = i + 1 };
        }
    }

    /// <summary>Close and nearly square-on, so the eight samples fill the view and their surfaces can be read.</summary>
    public override bool FramesItself => true;

    public override void Frame(Camera camera)
    {
        camera.Yaw = 0f;
        camera.Pitch = 0.12f;
        camera.Target = new Vector3(0f, -0.1f, 0f);
        camera.Distance = 5.2f;
        camera.FieldOfView = 40f;
    }
}
