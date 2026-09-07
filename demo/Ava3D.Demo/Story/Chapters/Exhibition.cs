// Everything here needs Animator, AnimationLayer and GltfModel, none of which exist in 12.1.0-preview.11.
// The public repository builds this same source against that package — see the long comment in
// Ava3D.Demo.Desktop.csproj — so without this guard the site's demo does not compile, and the film is one
// chapter shorter there until the next release. It comes back on its own when the package has the API.
#if !AVA3D_FROM_PACKAGE

using System.Numerics;

namespace Ava3D.Demo.Story;

/// <summary>
/// Chapter 4a. Out of the studio's east wall into a dead end with one turntable in it, and back.
///
/// <b>It is the only chapter in the film that walks into a room and out by the same door</b>, and the only
/// one where an exhibit moves under its own power. Both of those are the same decision: what this room
/// shows is a figure doing something, a figure doing something takes time rather than an angle, and a
/// visitor who has to keep walking to stay on schedule cannot be given forty seconds of it. So the route
/// stops instead. He steps in, stands still through three exhibits, and goes back up to the screens.
///
/// The room is on nobody's way anywhere, which is what let it be built at all — see
/// <see cref="Deck.Exhibits"/> on the void it stands in.
///
/// <b>The walk is three stops and a turn.</b> He comes in on the doorway's axis with the stage in
/// three-quarter view, crosses to the west side of it, comes back round to the south, and leaves. Each of
/// the three positions faces the stage from about two metres, which is where a figure under two metres
/// fills the frame without the lens bending it.
/// </summary>
internal sealed class Exhibition(Studio studio, Exhibits room) : Chapter
{
    /// <summary>How long it runs, as a constant the contents table can add up.</summary>
    public const float Length = 62f;

    /// <summary>When he turns for the door. Three seconds short of the last exhibit's dwell, so he leaves
    /// while the theropod is still running rather than in the pause after it.</summary>
    private const float Turns = 48f;

    public override string Title => "The hall of exhibits";

    public override float Duration => Length;

    /// <summary>
    /// Out of the studio's east door, three stops round the stage, and back out the way he came.
    ///
    /// It starts where chapter 8 stopped, in the lounge's north-east, because the two are consecutive
    /// seconds of one shot — and it ends there too, which is what lets the screens chapter pick up
    /// unchanged. That is the price of a dead end and it is worth paying once.
    ///
    /// Every stop is written twice, the same position at two times: the feet stop and the eye carries on
    /// to the next thing, and then the walk picks up from where it was left.
    /// </summary>
    public override Walk Walk { get; } = new(
        // It starts and ends in the studio's north doorway, where chapter 4 stopped and where chapter 5
        // begins, because a dead end has to hand the route back exactly where it took it.
        new Step(0f, Studio.At(3.4f, 1.2f), Exhibits.Doorway),

        // Two and a half metres to the door in the east wall, squared up to it before he reaches it. A
        // straight line to a point inside the hall passes through the wall a metre from the hole in it,
        // and a doorway is 1.2 m wide against a capsule 0.68 m across — so a diagonal through one is a
        // shoulder through a jamb. The audit called it INSIDE plaster and it was right twice: once for
        // the wall, and once for the assumption that a door is a point rather than an axis.
        new Step(5f, Exhibits.Doorway + new Vector3(-1.1f, 0f, 0f), Exhibits.Doorway + new Vector3(4f, 0f, 0f)),
        new Step(9f, Exhibits.Doorway + new Vector3(1.4f, 0f, 0f), Exhibits.Stage),

        // First stop: inside the door, with the stage off to the north-east in three-quarter view.
        new Step(14f, Exhibits.At(-2.3f, -0.6f), Exhibits.Stage),
        new Step(21f, Exhibits.At(-2.3f, -0.6f), Exhibits.Stage),

        // Round the south of the stage rather than past it. Crossing between two stops that both look at
        // the same point means walking a circle around it, and the closer the arc the faster the head
        // turns — the first pass cut inside and the audit measured 1730 degrees a second, which is not a
        // person looking at something, it is a person being spun.
        new Step(25f, Exhibits.At(0.6f, -2.2f), Exhibits.Stage),

        // Second: the east side, which is the side the room's own fill is on.
        new Step(30f, Exhibits.At(3.5f, 0.6f), Exhibits.Stage),
        new Step(35f, Exhibits.At(3.5f, 0.6f), Exhibits.Stage),

        // Third: north of the stage, looking back south at it — the only view in the room with the
        // doorway behind the exhibit rather than behind the visitor.
        new Step(41f, Exhibits.At(1.4f, 2.6f), Exhibits.Stage),
        new Step(Turns, Exhibits.At(1.4f, 2.6f), Exhibits.Stage),

        // Out round the north of the stage. The straight line from the last stop to the door passes a
        // metre and a half from the middle of the turntable, and the theropod sweeps a circle of one
        // four — so the shortest way out of this room is through the exhibit, which is what the audit
        // reported as -0.32 m from TRex_Body.
        new Step(51f, Exhibits.At(-1.5f, 2.4f), Exhibits.Doorway),
        new Step(54f, Exhibits.Doorway + new Vector3(1.4f, 0f, 0f), Exhibits.Doorway + new Vector3(-4f, 0f, 0f)),
        new Step(57f, Exhibits.Doorway + new Vector3(-1.1f, 0f, 0f), Studio.Exit),
        new Step(Length, Studio.At(3.4f, 1.2f), PatternShop.Entrance));

    /// <summary>
    /// Both rooms, the whole chapter. He can see back through the door into the lounge from every stop in
    /// here, and the lounge's four screens are the brightest thing in the building — hiding it would put a
    /// black rectangle in a doorway two metres from the lens.
    /// </summary>
    public override void Enter(Hall hall)
    {
        hall.Occupy(Deck.StudioRoom, Deck.ExhibitsRoom);
        hall.Ambient(0.055f, 0.026f);

        // Three in here and two of the studio's behind the door. Five, against a budget written as four —
        // and the two through the doorway are the reason: a black rectangle two metres from the lens reads
        // as a fault rather than as the room he has just left.
        foreach (var lamp in room.Lamps)
            lamp.Dim(1f);

        studio.Way.Dim(0.7f);
        studio.Entry.Dim(0.4f);

        hall.Use(
            room.Key.Light, room.Fill.Light, room.Way.Light,
            studio.Way.Light, studio.Entry.Light);
    }

    public override void Update(Hall hall, float seconds) => room.Show(seconds);

    /// <summary>
    /// Three captions, one an exhibit, and the last of them is the only claim in the film that needs a
    /// verb.
    /// </summary>
    public override string? Caption(float seconds) => seconds switch
    {
        >= 16f and < 23f => "A scan. Seventeen thousand triangles somebody photographed.",
        >= 30f and < 37f => "A machine. Every plate of it is arithmetic.",
        >= 41f and < 48f => "And this one walks — on the spot, because the stage is turning.",
        _ => null
    };
}

#endif
