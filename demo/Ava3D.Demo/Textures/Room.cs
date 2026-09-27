using System.Numerics;
using Ava3D.Materials;

namespace Ava3D.Demo.Textures;

/// <summary>
/// The gallery's surfaces — oak boards, plaster, limestone, wool, walnut, brushed steel and worn iron — as
/// recipes from the material library, and three paintings, which are art and drawn here.
///
/// <b>Held near grey.</b> Every recipe below is neutral in colour, and the scene tints it through the
/// material's own base colour: one plaster is the wall, the ceiling, the joinery and the mounts, told apart
/// by a factor. The maps are baked once and shared by all of them.
///
/// <b>Projected, not unwrapped.</b> The room is thirty-odd boxes swept out of a Blender script with no unwrap
/// worth painting into, so each scene lays these maps with a projection and a density in repeats per metre —
/// see <c>GalleryScene.Wear</c> — which is why <see cref="MaterialRecipe.TileMetres"/> is not set here.
///
/// <b>The fine end is not here.</b> Below about 2 mm a texel, surface comes from the scene's detail layer,
/// one field shared by every material in the room — see <c>GalleryScene.Dress</c>.
/// </summary>
public static class Room
{
    /// <summary>An oak board floor, varnished: twelve boards to the tile.</summary>
    public static Wood Oak { get; } = Wood.Oak with { Planks = 12, Finish = WoodFinish.Varnished, Seed = 31 };

    /// <summary>A walnut slab, oiled rather than varnished, and one board. For the bench and the frames.</summary>
    public static Wood Walnut { get; } = Wood.Walnut with { Planks = 0, Seed = 71 };

    /// <summary>Trowelled plaster, near white: the walls, the ceiling and, finer and glossier, the joinery.</summary>
    public static Concrete Plaster { get; } = Concrete.Plaster with { Colour = new(0.88f), Roughness = 0.92f, Seed = 21 };

    /// <summary>Honed stone for the plinth: a fine even grain, grey, and rough enough to hold no highlight.</summary>
    public static Stone Limestone { get; } = Stone.Sandstone with
    {
        Name = "Plinth stone", Colour = new(0.62f, 0.61f, 0.59f), Accent = new(0.50f, 0.49f, 0.47f), Roughness = 0.85f, Seed = 47
    };

    /// <summary>A flat-woven wool rug.</summary>
    public static Fabric Wool { get; } = Fabric.Wool with
    {
        Colour = new(0.62f), Weave = FabricWeave.Plain, Threads = 44f, Seed = 63
    };

    /// <summary>Worn cast iron, for the robot on the turntable: scratched bright, tarnished in its hollows.</summary>
    public static Metal Iron { get; } = Metal.Iron with { Wear = 0.6f, Oxidation = 0.15f, Seed = 91 };

    /// <summary>Brushed steel: the spotlight barrels and the bench legs.</summary>
    public static Metal Brushed { get; } = Metal.StainlessSteel with { Seed = 83 };

    /// <summary>
    /// Puts <paramref name="recipe"/>'s maps on an existing material — a glTF model's, which the model's meshes
    /// already hold — and its base colour, roughness and metalness. The caller lays the maps.
    /// </summary>
    public static void Apply(Material material, MaterialRecipe recipe)
    {
        var made = recipe.ToMaterial();
        material.BaseColorTexture = made.BaseColorTexture;
        material.MetallicRoughnessTexture = made.MetallicRoughnessTexture;
        material.NormalTexture = made.NormalTexture;
        material.BaseColor = made.BaseColor;
        material.Roughness = made.Roughness;
        material.Metallic = made.Metallic;
    }

    /// <summary>
    /// A new material wearing <paramref name="recipe"/>, tinted and laid in world space at
    /// <paramref name="density"/> repeats per metre — for rooms, which never move, so two identical walls read
    /// different parts of one map.
    /// </summary>
    public static Material Laid(MaterialRecipe recipe, Vector3 tint, UvSource source, float density, float roughness = 1f)
    {
        var material = recipe.ToMaterial();
        material.BaseColor = new Vector4(tint, 1f);
        material.Roughness = roughness;
        material.UvSource = source;
        material.UvSpace = MappingSpace.World;
        material.UvDensity = density;
        material.UvSharpness = 6f;
        return material;
    }

    /// <summary>
    /// One of three paintings for the back wall, by index.
    ///
    /// Original abstracts rather than anything recognisable, for the reason the rest of this folder is
    /// generated at all: the demo ships under a licence that lets anybody reuse its source, and a
    /// photograph of somebody's painting does not. These are three colour fields with a mark in each —
    /// enough to read as pictures from four metres, which is where the camera is.
    ///
    /// The only material in the room sampled through the mesh's own texture coordinates: a picture has a
    /// top and a frame to fill, which is exactly what a projection cannot express.
    /// </summary>
    public static Texture Artwork(int index, int size = 320)
    {
        size = Math.Max(32, size);
        var seed = 200 + index * 37;

        return Procedural.Encode(size, $"artwork {index}", TextureWrap.ClampToEdge, (x, y, px) =>
        {
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            // The canvas under the paint, in every one of them: a slow tonal drift and a fine tooth.
            var drift = Fbm(u, v, 3, 3, 3, seed);
            var tooth = Fbm(u, v, 60, 60, 2, seed + 5);

            Vector3 colour;

            switch (index % 3)
            {
                case 0:
                {
                    // Ochre over sienna, with the horizon a third of the way down and a darker block
                    // floating above it.
                    var ground = new Vector3(0.62f, 0.44f, 0.20f);
                    var sky = new Vector3(0.78f, 0.62f, 0.34f);

                    colour = Vector3.Lerp(sky, ground, Smooth(0.34f, 0.52f, v + (drift - 0.5f) * 0.10f));

                    var block = Smooth(0.20f, 0.24f, u) * (1f - Smooth(0.74f, 0.78f, u))
                                * Smooth(0.14f, 0.18f, v) * (1f - Smooth(0.40f, 0.44f, v));
                    colour = Vector3.Lerp(colour, new Vector3(0.34f, 0.18f, 0.11f), block * 0.82f);
                    break;
                }

                case 1:
                {
                    // Indigo, with one pale diagonal sweep across it and flecks in the dark half.
                    colour = new Vector3(0.10f, 0.14f, 0.27f) * (0.78f + 0.5f * drift);

                    var band = 1f - Smooth(0.0f, 0.16f, MathF.Abs(u * 0.8f + v * 0.9f - 0.86f));
                    colour = Vector3.Lerp(colour, new Vector3(0.80f, 0.83f, 0.88f), band * 0.72f);

                    var fleck = Smooth(0.80f, 0.95f, Fbm(u, v, 26, 26, 2, seed + 9));
                    colour += new Vector3(0.30f, 0.26f, 0.16f) * fleck * (1f - band);
                    break;
                }

                default:
                {
                    // Sage, with concentric arcs about a centre off the bottom-left corner and one red
                    // line through them. The line is the only saturated mark in the room.
                    var d = MathF.Sqrt((u - 0.18f) * (u - 0.18f) + (v - 0.92f) * (v - 0.92f));
                    var arc = d * 7.5f + (drift - 0.5f) * 0.8f;
                    var wave = MathF.Abs(arc - MathF.Floor(arc) - 0.5f) * 2f;

                    colour = Vector3.Lerp(
                        new Vector3(0.30f, 0.36f, 0.28f),
                        new Vector3(0.48f, 0.54f, 0.40f),
                        Smooth(0.25f, 0.75f, wave));

                    var line = 1f - Smooth(0.004f, 0.016f, MathF.Abs(v - 0.30f - (u - 0.5f) * 0.12f));
                    colour = Vector3.Lerp(colour, new Vector3(0.62f, 0.16f, 0.12f), line * 0.9f);
                    break;
                }
            }

            colour *= 0.93f + 0.14f * tooth;

            px[0] = Procedural.Byte(colour.X);
            px[1] = Procedural.Byte(colour.Y);
            px[2] = Procedural.Byte(colour.Z);
            px[3] = 255;
        });
    }

    /// <summary>
    /// The room as an environment map: what the metal in it reflects, and where its ambient light comes
    /// from.
    ///
    /// A gallery is a dark box with bright fittings in the ceiling, and that is a shape a two-colour
    /// hemisphere cannot make: the hemisphere puts its brightest value at the zenith and grades smoothly
    /// down, so every metal surface under it is a vertical ramp. This puts three warm pools overhead and
    /// leaves the walls dim, which is what makes the spotlight barrels and the bench legs read as being in
    /// this room rather than in a studio somewhere.
    ///
    /// Equirectangular, u once round the horizon and v from straight up at 0 to straight down at 1 — see
    /// <see cref="EnvironmentLight.Texture"/>. Raw pixels rather than PNG, because it is prefiltered on the
    /// spot and encoding it would only mean decoding it a millisecond later.
    /// </summary>
    public static Texture Gallery(int width = 256, int height = 128)
    {
        width = Math.Max(8, width);
        height = Math.Max(4, height);

        var pixels = new byte[width * height * 4];

        for (var y = 0; y < height; y++)
        {
            var v = (y + 0.5f) / height;

            for (var x = 0; x < width; x++)
            {
                var u = (x + 0.5f) / width;

                // The walls: dimmer as they go down, and a step at the floor line so a reflection has an
                // edge to sit on rather than one continuous gradient.
                var wall = Lerp(0.070f, 0.030f, Smooth(0.12f, 0.66f, v));
                if (v > 0.66f)
                    wall *= 0.55f;

                var r = wall * 1.00f;
                var g = wall * 0.99f;
                var b = wall * 1.04f;

                // The ceiling wash, as a disc about the pole. A rectangle at the top of an equirectangular
                // image comes out as a four-cornered star.
                var wash = 1f - Smooth(0.02f, 0.20f, v);
                r += wash * 0.16f;
                g += wash * 0.15f;
                b += wash * 0.13f;

                // Three fittings on the track, warm and small, at the height the real ones hang at.
                foreach (var at in new[] { 0.22f, 0.50f, 0.78f })
                {
                    var du = MathF.Abs(u - at);
                    du = MathF.Min(du, 1f - du);

                    var lamp = (1f - Smooth(0.010f, 0.045f, du)) * (1f - Smooth(0.03f, 0.13f, MathF.Abs(v - 0.11f)));

                    r += lamp * 0.95f;
                    g += lamp * 0.86f;
                    b += lamp * 0.70f;
                }

                // The floor bounce: warm, broad, and the reason a figure's underside is not black.
                var bounce = Smooth(0.70f, 1.0f, v);
                r += bounce * 0.045f;
                g += bounce * 0.036f;
                b += bounce * 0.026f;

                var i = (y * width + x) * 4;
                pixels[i + 0] = Procedural.Byte(r);
                pixels[i + 1] = Procedural.Byte(g);
                pixels[i + 2] = Procedural.Byte(b);
                pixels[i + 3] = 255;
            }
        }

        return Texture.FromPixels(pixels, width, height, "gallery environment");
    }

    // -------------------------------------------------------------------------------------------------
    // Tiling value noise. Two periods rather than one, which is the only thing here that is not standard:
    // a grain that runs along a board needs a low frequency down its length and a high one across it, and
    // a field with one period cannot express that. Both stay integers as the octaves double, which is what
    // keeps the result tileable.
    // -------------------------------------------------------------------------------------------------

    private static float Fbm(float u, float v, int pu, int pv, int octaves, int seed, float persistence = 0.5f)
    {
        pu = Math.Max(1, pu);
        pv = Math.Max(1, pv);

        var sum = 0f;
        var amplitude = 1f;
        var total = 0f;

        for (var o = 0; o < Math.Clamp(octaves, 1, 8); o++)
        {
            sum += Lattice(u * pu, v * pv, pu, pv, seed + o * 101) * amplitude;
            total += amplitude;
            amplitude *= persistence;
            pu *= 2;
            pv *= 2;
        }

        return total > 0f ? sum / total : 0f;
    }

    private static float Lattice(float x, float y, int pu, int pv, int seed)
    {
        var x0 = (int)MathF.Floor(x);
        var y0 = (int)MathF.Floor(y);

        var fx = x - x0;
        var fy = y - y0;

        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        float At(int a, int b) => Hash(Mod(a, pu), Mod(b, pv), seed);

        var top = Lerp(At(x0, y0), At(x0 + 1, y0), fx);
        var bottom = Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx);

        return Lerp(top, bottom, fy);
    }

    private static int Mod(int v, int period) => (v % period + period) % period;

    private static float Hash(int x, int y, int seed)
    {
        var h = x * 374761393 + y * 668265263 + seed * 1442695041;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Hermite ramp from 0 at <paramref name="a"/> to 1 at <paramref name="b"/>.</summary>
    private static float Smooth(float a, float b, float x)
    {
        if (b <= a)
            return x >= b ? 1f : 0f;

        var t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
