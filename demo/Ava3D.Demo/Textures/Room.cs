using System.Numerics;

namespace Ava3D.Demo.Textures;

/// <summary>
/// The gallery's surfaces — oak boards, plaster, limestone, wool, walnut, brushed steel and three
/// paintings — as tiling maps generated in code.
///
/// <see cref="Procedural"/> says why the demo generates its textures rather than shipping them, and all of
/// that applies here. What this file adds is a room's worth of them, and three decisions worth stating
/// because each one is a place the obvious thing is wrong.
///
/// <b>Three maps and no occlusion map.</b> A glTF material has five and these carry three. The reason is
/// specific: every backend samples the occlusion map with the mesh's own texture coordinates, while base
/// colour, metallic-roughness and the normal go through the projection — so an occlusion map on a projected
/// material would be read with coordinates nothing else in the material is using. The occlusion these
/// surfaces want is in their joints and their weave, and it is multiplied into the base colour instead,
/// where it is correct under any coordinate at all. It costs a map and a sampler unit less than doing it
/// properly, and on a surface whose crevices are a millimetre deep nobody can tell the two apart.
///
/// <b>Projected, not unwrapped.</b> The room is thirty-odd boxes swept out of a Blender script and there is
/// no unwrap anywhere in it worth painting into — so every material here is used with
/// <see cref="UvSource.Triplanar"/> or one of the planar sources, and its density is set in repeats per
/// metre. That number is the whole reason it is done this way: 0.55 repeats a metre on the floor and 3
/// on a spotlight barrel are the same kind of statement, and the texel density comes out right on a 6 m
/// floor and a 28 mm skirting board without anybody scaling anything.
///
/// <b>The fine end is not here.</b> Nothing below tries to carry sub-millimetre surface: at the densities
/// these are used at, a 256-pixel tile is about 2 mm a texel and that is where it stops. What happens below
/// that is the scene's detail layer, which is one field shared by every material in the room — see
/// <c>GalleryScene.Dress</c>, where each surface says how much of it to take.
/// </summary>
public static class Room
{
    /// <summary>
    /// The three maps of one surface, generated together from one height field so they agree.
    /// </summary>
    public sealed record Surface
    {
        /// <summary>sRGB colour, with the surface's own occlusion already multiplied in.</summary>
        public required Texture BaseColor { get; init; }

        /// <summary>glTF packing: roughness in green, metallic in blue, linear.</summary>
        public required Texture MetallicRoughness { get; init; }

        /// <summary>Tangent-space normal, from the height field by central difference.</summary>
        public required Texture Normal { get; init; }
    }

    /// <summary>
    /// Sawn boards: a plank floor, or with <paramref name="boards"/> at zero a single slab.
    ///
    /// One generator for both because they are one material seen at two sizes — the difference between a
    /// gallery floor and a bench top is the joints and the colour, and everything that makes either read as
    /// timber is the grain, which is the same construction in both.
    /// </summary>
    /// <param name="colour">Linear-ish base tint. The grain and the per-board tone multiply this.</param>
    /// <param name="boards">Boards across the tile, or 0 for an unjointed slab.</param>
    /// <param name="roughness">Roughness of the finish: 0.3 is a satin varnish, 0.5 an oiled surface.</param>
    public static Surface Timber(
        int size, Vector3 colour, int boards, float roughness, int seed, string name)
    {
        size = Math.Max(16, size);

        var height = new float[size * size];
        var joints = new float[size * size];
        var rings = new float[size * size];
        var pores = new float[size * size];
        var tones = new float[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            var joint = 0f;
            var tone = 0.5f;

            if (boards > 0)
            {
                var across = v * boards;
                var row = (int)MathF.Floor(across);
                var fv = across - row;

                // Every row starts at its own phase along the board, so the end joints stagger instead of
                // lining up into a grid — which is the one thing that gives a tiled floor away instantly.
                var along = u + Hash(row, 17, seed);
                var bay = (int)MathF.Floor(along * 2f);
                var fu = along * 2f - bay;

                // Distance to the nearest edge of this board. The ends are a shallower joint than the long
                // sides, which is what a real floor does: the sides are two chamfers meeting and the ends
                // are a butt.
                var side = MathF.Min(fv, 1f - fv);
                var end = MathF.Min(fu, 1f - fu);

                joint = 1f - Smooth(0.007f, 0.024f, MathF.Min(side, end * 1.7f));
                tone = Hash(row, bay, seed + 5);
            }

            // The grain runs along the board: low frequency down its length, high frequency across it.
            // Getting those two the same way round is the whole of what makes this read as timber rather
            // than as marble.
            var g = Fbm(u, v, 3, 40, 4, seed + 3);
            var band = g * 9f;
            var ring = MathF.Abs(band - MathF.Floor(band) - 0.5f) * 2f;

            var pore = Smooth(0.58f, 0.96f, Fbm(u, v, 7, 96, 3, seed + 9));

            joints[i] = joint;
            rings[i] = ring;
            pores[i] = pore;
            tones[i] = tone;

            height[i] = Math.Clamp(0.62f + 0.16f * ring - 0.10f * pore - 0.85f * joint, 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, $"{name} base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;

            // Four multipliers, each one thing: which board this is, where the grain is, the open pores,
            // and the joint — the last of which is this map's occlusion as well as its colour.
            var shade = (0.88f + 0.26f * tones[i])
                        * (0.82f + 0.30f * rings[i])
                        * (1f - 0.16f * pores[i])
                        * (1f - 0.52f * joints[i]);

            px[0] = Procedural.Byte(colour.X * shade);
            px[1] = Procedural.Byte(colour.Y * shade);
            px[2] = Procedural.Byte(colour.Z * shade);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, $"{name} metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                // A varnish is smoothest on the flat of the board, rougher where the pores are open and
                // rougher again in the joint, where no finish ever quite reaches.
                var rough = roughness + 0.16f * pores[i] + 0.26f * joints[i] - 0.05f * rings[i];

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(rough, 0.05f, 0.98f));
                px[2] = 0;
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 2.4f, name: $"{name} normal")
        };
    }

    /// <summary>A pale oak board floor, satin varnished.</summary>
    public static Surface Oak(int size = 512) =>
        Timber(size, new Vector3(0.60f, 0.47f, 0.33f), boards: 12, roughness: 0.30f, seed: 31, name: "oak");

    /// <summary>A walnut slab, oiled rather than varnished. For the bench.</summary>
    public static Surface Walnut(int size = 256) =>
        Timber(size, new Vector3(0.31f, 0.24f, 0.18f), boards: 0, roughness: 0.42f, seed: 71, name: "walnut");

    /// <summary>
    /// Trowelled plaster: the walls, the ceiling and — at a much finer density and a lower roughness — the
    /// painted joinery.
    ///
    /// Nearly white and nearly flat, which is the difficult kind. A wall has almost no texture and reading
    /// as a wall depends entirely on the little it has: a slow undulation from the float, a fine orange
    /// peel from the roller, and roughness that varies with both. Take those away and it is a coloured
    /// plane, which is what the room looked like before this file existed.
    /// </summary>
    public static Surface Plaster(int size = 256, int seed = 21)
    {
        size = Math.Max(16, size);

        var height = new float[size * size];
        var fine = new float[size * size];
        var slow = new float[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            slow[i] = Fbm(u, v, 2, 2, 2, seed);
            fine[i] = Fbm(u, v, 20, 20, 4, seed + 11);

            height[i] = Math.Clamp(0.20f * slow[i] + 0.80f * fine[i], 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, "plaster base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;

            // Held near white on purpose: this map is tinted by the material's own base colour, so the
            // same plaster is a wall at 0.46, a ceiling at 0.24 and a skirting at 0.62 without three maps.
            var shade = 0.90f * (0.975f + 0.05f * slow[i]) * (0.97f + 0.06f * fine[i]);

            var v8 = Procedural.Byte(shade);
            px[0] = v8;
            px[1] = v8;
            px[2] = (byte)Math.Min(255, v8 + 2);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, "plaster metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(0.94f - 0.12f * fine[i] - 0.03f * slow[i], 0.2f, 1f));
                px[2] = 0;
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 1.1f, name: "plaster normal")
        };
    }

    /// <summary>
    /// Honed limestone, for the plinth: fine shell speckle and a few slow veins.
    ///
    /// The veins are domain-warped rather than drawn, which is the difference between stone and wallpaper.
    /// A sine through a warped coordinate wanders, forks where the warp folds back on itself, and never
    /// repeats at a spacing the eye can measure — and it is three lines.
    /// </summary>
    public static Surface Limestone(int size = 384, int seed = 47)
    {
        size = Math.Max(16, size);

        var height = new float[size * size];
        var speck = new float[size * size];
        var veins = new float[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            var warp = Fbm(u, v, 3, 3, 4, seed) - 0.5f;
            var line = (u * 2f + v * 0.7f + warp * 2.4f) * 3f;
            var saw = MathF.Abs(line - MathF.Floor(line) - 0.5f) * 2f;

            speck[i] = Fbm(u, v, 48, 48, 3, seed + 13);
            veins[i] = Smooth(0.94f, 1f, saw) * (0.30f + 0.70f * Fbm(u, v, 5, 5, 2, seed + 29));

            // Stone is not smooth: the speckle is what a honed finish leaves, and it is the only thing
            // keeping a plinth from reading as painted MDF.
            height[i] = Math.Clamp(0.5f + 0.5f * speck[i] - 0.09f * veins[i], 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, "limestone base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;
            var shade = 0.70f * (0.90f + 0.18f * speck[i]) + 0.07f * veins[i];

            px[0] = Procedural.Byte(shade * 1.00f);
            px[1] = Procedural.Byte(shade * 0.99f);
            px[2] = Procedural.Byte(shade * 0.96f);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, "limestone metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                // The veins are a harder mineral than the matrix, so they take the hone better and come
                // out smoother. That is why a polished slab shows its veining as a sheen and not a colour.
                var rough = 0.52f + 0.16f * speck[i] - 0.22f * veins[i];

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(rough, 0.12f, 0.95f));
                px[2] = 0;
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 1.6f, name: "limestone normal")
        };
    }

    /// <summary>
    /// A flat-woven wool rug: warp and weft, each thread rounded, with fibre noise over the lot.
    ///
    /// The weave is a checkerboard of which thread is on top, and the height is a ridge running the
    /// thread's own way inside each cell. That is genuinely all a plain weave is, and the reason it is
    /// worth doing rather than reaching for noise is that a viewer knows what cloth looks like — an
    /// isotropic surface at this scale reads as concrete however it is coloured.
    /// </summary>
    public static Surface Wool(int size = 256, int threads = 44, int seed = 63)
    {
        size = Math.Max(16, size);
        threads = Math.Max(2, threads);

        var height = new float[size * size];
        var over = new float[size * size];
        var fibre = new float[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            var cu = u * threads;
            var cv = v * threads;
            var iu = (int)MathF.Floor(cu);
            var iv = (int)MathF.Floor(cv);
            var fu = cu - iu;
            var fv = cv - iv;

            // Which of the two threads is on top in this cell, and therefore which way the ridge runs.
            var warp = (iu + iv) % 2 == 0;
            var ridge = warp
                ? MathF.Sin(fv * MathF.PI)
                : MathF.Sin(fu * MathF.PI);

            fibre[i] = Fbm(u, v, 40, 40, 4, seed);
            over[i] = warp ? 1f : 0f;

            height[i] = Math.Clamp(ridge * 0.82f + fibre[i] * 0.18f, 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, "wool base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;

            // The thread below the crossing is in shadow from the one above it: the weave's own occlusion,
            // and most of what makes cloth read as cloth in a still image.
            var shade = 0.78f * (0.55f + 0.45f * height[i]) * (0.86f + 0.28f * fibre[i]);
            shade *= 0.94f + 0.12f * over[i];

            px[0] = Procedural.Byte(shade);
            px[1] = Procedural.Byte(shade * 0.98f);
            px[2] = Procedural.Byte(shade * 0.97f);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, "wool metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(0.97f - 0.10f * height[i] + 0.05f * fibre[i], 0.5f, 1f));
                px[2] = 0;
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 1.9f, name: "wool normal")
        };
    }


    /// <summary>
    /// Worn cast iron: scratched, pitted, and tarnished in patches. What an automaton that has been
    /// standing in a workshop for a century is made of.
    ///
    /// <b>The scratches are drawn, not noised.</b> Stretched noise is the obvious way to get streaks and
    /// it gets the wrong ones: noise stretched along an axis has no ends, so it reads as brushing — a
    /// direction the whole surface agrees on. Wear does not agree on anything. It is a few hundred
    /// individual marks, each with a start, a length and a direction of its own, crossing each other at
    /// every angle, and the only way to that is to draw them. Two hundred segments is a loop over about
    /// twenty thousand samples, which costs nothing and looks like a century.
    ///
    /// <b>What makes a scratch read is the roughness, not the colour.</b> A scratch in a metal is fresh
    /// metal: the tarnish is off it, so it is <i>smoother</i> than what surrounds it and catches the light
    /// as a bright line at a glancing angle and disappears head-on. Drawing them as pale lines in the base
    /// colour instead is the standard mistake, and it produces a surface that looks drawn on, because it
    /// is: the marks do not move as the light does.
    /// </summary>
    public static Surface Iron(int size = 512, int seed = 91)
    {
        size = Math.Max(32, size);

        var height = new float[size * size];
        var scratch = new float[size * size];
        var tarnish = new float[size * size];
        var pit = new float[size * size];

        var rng = new Random(seed);

        // Two hundred marks, most of them short. The long ones are what the eye follows and the short
        // ones are what stops it counting them.
        for (var n = 0; n < 200; n++)
        {
            var x = rng.NextSingle() * size;
            var y = rng.NextSingle() * size;

            var angle = rng.NextSingle() * MathF.Tau;
            var dx = MathF.Cos(angle);
            var dy = MathF.Sin(angle);

            var length = size * (0.02f + MathF.Pow(rng.NextSingle(), 2.2f) * 0.42f);
            var deep = 0.35f + rng.NextSingle() * 0.65f;
            var width = rng.NextSingle() < 0.25f ? 1.6f : 0.8f;

            for (var step = 0f; step < length; step += 0.5f)
            {
                // A mark fades in and out rather than starting and stopping, which is what a tool does
                // when it is dragged across something rather than punched into it.
                var along = step / length;
                var fade = MathF.Sin(along * MathF.PI);

                var px = x + dx * step;
                var py = y + dy * step;

                for (var w = -width; w <= width; w += 0.5f)
                {
                    var ix = Mod((int)MathF.Round(px - dy * w), size);
                    var iy = Mod((int)MathF.Round(py + dx * w), size);

                    var across = 1f - Math.Clamp(MathF.Abs(w) / (width + 0.5f), 0f, 1f);
                    scratch[iy * size + ix] = MathF.Max(scratch[iy * size + ix], deep * fade * across);
                }
            }
        }

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            // Slow patches where the surface has gone dull, and a finer field inside them so the edge of
            // a patch is ragged rather than a contour line.
            tarnish[i] = Smooth(0.35f, 0.75f, Fbm(u, v, 3, 3, 3, seed + 5))
                         * (0.55f + 0.45f * Fbm(u, v, 12, 12, 3, seed + 11));

            // Casting pits: small, deep, and sparse. Thresholded high so most of the surface has none.
            pit[i] = Smooth(0.86f, 0.99f, Fbm(u, v, 26, 26, 2, seed + 17));

            height[i] = Math.Clamp(0.55f + 0.30f * scratch[i] - 0.42f * pit[i]
                                   + 0.10f * (Fbm(u, v, 40, 40, 3, seed + 23) - 0.5f), 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, "iron base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;

            // Iron's own grey, taken down where it has dulled and down again in the pits. The scratches
            // lift it barely at all — see the note above about where a scratch actually shows.
            var shade = 0.80f * (1f - 0.34f * tarnish[i]) * (1f - 0.30f * pit[i]);
            shade *= 0.96f + 0.10f * scratch[i];

            px[0] = Procedural.Byte(shade * 1.00f);
            px[1] = Procedural.Byte(shade * 0.995f);
            px[2] = Procedural.Byte(shade * 0.98f);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, "iron metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                // Dull where it is tarnished, dull in the pits, and polished along every scratch.
                var rough = 0.62f + 0.26f * tarnish[i] + 0.12f * pit[i] - 0.30f * scratch[i];

                // Tarnish is an oxide, and an oxide is not a metal. Dropping the metallic where the
                // surface has dulled is what keeps the dull patches from reading as dark chrome.
                var metal = 1f - 0.35f * tarnish[i] - 0.25f * pit[i];

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(rough, 0.12f, 0.95f));
                px[2] = Procedural.ByteLinear(Math.Clamp(metal, 0f, 1f));
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 2.1f, name: "iron normal")
        };
    }

    /// <summary>
    /// Brushed stainless, for the track, the fittings and the bench legs.
    ///
    /// A metal has no diffuse colour at all — it is only what it reflects — so the only thing this map can
    /// do to make one metal different from another is vary the roughness, and the only thing that makes
    /// brushed steel look brushed is that the variation is <i>streaked</i>. Isotropic noise on a metal
    /// reads as dirt.
    /// </summary>
    public static Surface Brushed(int size = 256, int seed = 83)
    {
        size = Math.Max(16, size);

        var height = new float[size * size];
        var streak = new float[size * size];

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var i = y * size + x;
            var u = (x + 0.5f) / size;
            var v = (y + 0.5f) / size;

            // Fine across the brush stroke, coarse along it. Three octaves is plenty; the fourth is below
            // a texel at every density this is used at.
            streak[i] = Fbm(u, v, 150, 6, 3, seed);
            height[i] = Math.Clamp(0.5f + (streak[i] - 0.5f) * 0.5f, 0f, 1f);
        }

        var baseColor = Procedural.Encode(size, "steel base colour", TextureWrap.Repeat, (x, y, px) =>
        {
            var i = y * size + x;

            // Steel's own reflectance, barely modulated. On a metal this is the specular colour, so pushing
            // contrast into it is how a hull ends up looking like painted plastic.
            var shade = 0.57f * (0.96f + 0.08f * streak[i]);

            px[0] = Procedural.Byte(shade);
            px[1] = Procedural.Byte(shade * 1.00f);
            px[2] = Procedural.Byte(shade * 1.02f);
            px[3] = 255;
        });

        var metallicRoughness = Procedural.Encode(
            size, "steel metallic-roughness", TextureWrap.Repeat, (x, y, px) =>
            {
                var i = y * size + x;

                px[0] = 0;
                px[1] = Procedural.ByteLinear(Math.Clamp(0.26f + 0.20f * streak[i], 0.08f, 0.9f));
                px[2] = Procedural.ByteLinear(1f);
                px[3] = 255;
            });

        return new Surface
        {
            BaseColor = baseColor,
            MetallicRoughness = metallicRoughness,
            Normal = Procedural.NormalFromHeight(size, height, 0.6f, name: "steel normal")
        };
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
