using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Settings that name the layer their piece stands on.</summary>
public interface IOnLayer
{
    /// <summary>The layer, or null for the ground.</summary>
    string? Layer { get; }
}

/// <summary>A number of courses in one column.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Course">The course, or how many.</param>
public readonly record struct ColumnCourse(Column At, int Course);

/// <summary>What a monument states, in its own frame.</summary>
/// <param name="Size">Its extent.</param>
/// <param name="Core">The bedrock centre inside it, or null for a solid one.</param>
/// <param name="Float">The air over its plate, or null without a plate.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record DestroyableSettings(BlockSize Size, BlockSize? Core = null, int? Float = null, string? Layer = null) : IOnLayer;

/// <summary>What a core states.</summary>
/// <param name="Size">The edge of its casing.</param>
/// <param name="Height">Its height.</param>
/// <param name="Shell">How thick the casing is.</param>
/// <param name="OpenTop">Whether its lava is open to the sky.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record CoreSettings(int Size, int Height, int Shell, bool OpenTop = false, string? Layer = null) : IOnLayer;

/// <summary>What a control point states.</summary>
/// <param name="Size">The edge of its pad.</param>
/// <param name="Shape">The shape of its pad, a <see cref="ControlPointShapes"/> word.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
/// <param name="Falls">How far the ground falls under each column, once read.</param>
public sealed record ControlPointSettings(int Size, string Shape, string? Layer = null, IReadOnlyList<ColumnCourse>? Falls = null) : IOnLayer;

/// <summary>What an iron cube states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record CubeSettings(int Size, string? Layer = null) : IOnLayer;

/// <summary>What a chest states.</summary>
/// <param name="Items">What it holds.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
/// <param name="Lid">Whether the block over it is cleared.</param>
/// <param name="OnGround">Whether it stands on the ground, as a prop does.</param>
public sealed record ChestSettings(IReadOnlyList<ChestItem> Items, string? Layer = null, bool Lid = true, bool OnGround = false) : IOnLayer;

/// <summary>What a tree is built from.</summary>
/// <param name="Style">Its species and size, or its copied blocks.</param>
/// <param name="Seed">What its crown is drawn by.</param>
public sealed record TreeSettings(TreeStyle Style, uint Seed);

/// <summary>What a boulder is built from.</summary>
/// <param name="Style">Its form, size and rock.</param>
/// <param name="Seed">What its lumps are drawn by.</param>
/// <param name="Rise">How far its ground rises a block along x and z.</param>
public sealed record BoulderSettings(BoulderStyle Style, uint Seed, (double X, double Z) Rise = default);

/// <summary>What a cloud is built from.</summary>
/// <param name="Form">How its lobes lie.</param>
/// <param name="Span">How far its main lobe reaches, in blocks.</param>
/// <param name="Seed">What its rim is drawn by.</param>
public sealed record CloudSettings(CloudForm Form, double Span, uint Seed);

/// <summary>What a flag's banner states.</summary>
/// <param name="Color">Its colour.</param>
/// <param name="Yaw">The way it faces, or null for south.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record BannerSettings(string Color, double? Yaw = null, string? Layer = null) : IOnLayer;

/// <summary>What a goal's sky marker states.</summary>
/// <param name="Color">The colour of its wool.</param>
/// <param name="Width">Its columns along x.</param>
/// <param name="Depth">Its columns along z.</param>
public sealed record MarkerSettings(string Color, int Width = MarkerSeat.Size, int Depth = MarkerSeat.Size);

/// <summary>What a wool room or a spawn states.</summary>
/// <param name="Plan">The walls of the room, then those of each joined wing.</param>
/// <param name="Reach">How many courses its house reaches over its floor.</param>
/// <param name="House">The house round it, or null on open ground.</param>
/// <param name="Levels">Whether stone levels the ground under it.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record RoomSettings(IReadOnlyList<ColumnRect> Plan, int Reach, StatedHouse? House = null, bool Levels = false, string? Layer = null) : IOnLayer;

/// <summary>What a house is built from, for a room and for a building.</summary>
/// <param name="House">The house, or null for a room on open ground.</param>
/// <param name="Foundation">The stone that levels the ground under it, in its own frame.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record HouseSettings(StatedHouse? House, IReadOnlyList<BlockPlace>? Foundation = null, string? Layer = null) : IOnLayer;

/// <summary>What a pad states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Color">The colour of its wool, or null for a stated material.</param>
public sealed record PadSettings(int Size, string? Color = null);

/// <summary>What a wool states of the room it lies in.</summary>
/// <param name="Pad">The pad it lies on.</param>
/// <param name="Chests">Where each stack of two chests stands on it.</param>
/// <param name="Lower">What the lower chest of a stack holds.</param>
/// <param name="Upper">What the upper one holds.</param>
public sealed record WoolSpawnSettings(PadSettings Pad, IReadOnlyList<Frame> Chests, IReadOnlyList<ChestItem> Lower, IReadOnlyList<ChestItem> Upper);

/// <summary>What the monument of a wool states.</summary>
/// <param name="Color">The colour of the wool.</param>
public sealed record WoolMonumentSettings(string Color);

/// <summary>What an entrance line states.</summary>
/// <param name="From">One end, in its own frame.</param>
/// <param name="To">The other end.</param>
/// <param name="Layer">The layer it lies on, or null for the ground.</param>
public sealed record LineSettings(Column From, Column To, string? Layer = null) : IOnLayer;

/// <summary>An approach wall over the ground it crosses.</summary>
/// <param name="Columns">Its local columns, each with the course it starts at.</param>
/// <param name="Top">Its top course.</param>
public sealed record WallSettings(IReadOnlyList<ColumnCourse> Columns, int Top);

/// <summary>The line round the build areas.</summary>
/// <param name="Columns">Its columns in its own frame.</param>
public sealed record OutlineSettings(Columns Columns);

/// <summary>The water under the build areas.</summary>
/// <param name="Columns">Its columns in its own frame.</param>
public sealed record ZoneWaterSettings(Columns Columns);

/// <summary>A score box and what stands round it.</summary>
/// <param name="Size">The box, its width along the door.</param>
/// <param name="Color">The colour of its floor.</param>
/// <param name="Standing">The blocks that stand within its reach, in its own frame.</param>
public sealed record ScoreBoxSettings(BlockSize Size, string Color, IReadOnlySet<BlockPlace> Standing);

/// <summary>Where a sign holder of the observer stand stands.</summary>
/// <param name="At">Its frame, in the frame of the pad.</param>
/// <param name="Course">Its course over the pad's.</param>
public readonly record struct HolderPlace(Frame At, int Course);

/// <summary>What an observer stand is built of and says.</summary>
/// <param name="Holders">Its sign holders.</param>
/// <param name="Platform">The columns of its stone, or null where the map builds it.</param>
/// <param name="MapName">What its signs call the map.</param>
/// <param name="Authors">Who made the map; none leaves the signs of the authors off.</param>
/// <param name="Gamemodes">What the map is played as; none leaves that line off.</param>
public sealed record ObserverSettings(IReadOnlyList<HolderPlace> Holders, ColumnRect? Platform, string MapName, IReadOnlyList<string> Authors, IReadOnlyList<string> Gamemodes);

/// <summary>What an enclosure states.</summary>
/// <param name="Copies">The drawn enclosure, then its images.</param>
/// <param name="Moves">The moves of the ground its layers lay, in order.</param>
public sealed record EnclosureSettings(IReadOnlyList<Enclosure> Copies, IReadOnlyList<PieceMove> Moves) : ILaysGround;

/// <summary>The bedrock that closes an enclosure in.</summary>
/// <param name="Blocks">Its blocks in its own frame, the lowest on course 0.</param>
public sealed record RimSettings(IReadOnlyList<BlockPlace> Blocks);

/// <summary>What a carve builds from, in its own frame.</summary>
/// <param name="Carve">The carve as stated.</param>
/// <param name="Areas">The outlines it is cut along.</param>
/// <param name="Ground">The ground it is cut out of.</param>
public sealed record CarveSettings(CarveSpec Carve, IReadOnlyList<MaskArea> Areas, CarveGround Ground);

/// <summary>The dressing a carve asks for.</summary>
/// <param name="Seed">What every draw is hashed from.</param>
public sealed record CaveDressing(int Seed);

/// <summary>Courses a carve opened one over another in one column.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Floor">The lowest open course.</param>
/// <param name="Top">The course over the highest open one.</param>
/// <param name="Stands">Whether the block under it is a floor to dress.</param>
/// <param name="Roofed">Whether a solid block lies over it.</param>
/// <param name="FreeUnder">The free courses under it.</param>
public readonly record struct CaveRun(Column At, int Floor, int Top, bool Stands, bool Roofed, int FreeUnder);

/// <summary>What the dressing of a cave builds from, in its own frame.</summary>
/// <param name="Seed">What every draw is hashed from.</param>
/// <param name="Runs">What the carve opened.</param>
/// <param name="SampleOf">The column whose draws a column shares.</param>
public sealed record CaveDressingSettings(int Seed, IReadOnlyList<CaveRun> Runs, Func<int, int, Column> SampleOf);

/// <summary>One column a fluid takes.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Ground">The top course of its ground.</param>
/// <param name="Line">The top course of the fluid.</param>
/// <param name="Bed">The course of its bed, or null where its ground stays.</param>
public readonly record struct FluidColumn(Column At, int Ground, int Line, int? Bed)
{
    /// <summary>The lowest course of the fluid.</summary>
    public int Floor => Math.Min(Bed ?? Ground, Ground) + 1;
}

/// <summary>A stretch of fluid on one bed.</summary>
/// <param name="Columns">The columns it fills.</param>
/// <param name="Shore">The columns of its bank, each with the course it lies at.</param>
/// <param name="Bank">What its bed and bank are laid with, if anything.</param>
public sealed record FluidBody(IReadOnlyList<FluidColumn> Columns, IReadOnlyList<ColumnCourse> Shore, TerrainMaterial? Bank);

/// <summary>What a fluid builds from, in its own frame.</summary>
/// <param name="Bodies">Its bodies, laid first to last.</param>
/// <param name="Fluid">The block it is filled with.</param>
/// <param name="SampleOf">The column whose pattern a column shares.</param>
/// <param name="Falls">Where its water falls past the edge of the ground.</param>
/// <param name="Dry">The map columns of its bed that kept clear ground leaves dry.</param>
public sealed record FluidSettings(IReadOnlyList<FluidBody> Bodies, BlockState Fluid, Func<int, int, Column> SampleOf, IReadOnlyList<BlockPlace> Falls, IReadOnlyList<Column> Dry)
{
    /// <summary>The blocks under the fluid that lose their grass.</summary>
    public IReadOnlyList<LaidBlock> Bared { get; init; } = [];

    /// <summary>The bed blocks a water's paint rules lay, over any bank.</summary>
    public IReadOnlyList<LaidBlock> Ruled { get; init; } = [];
}

/// <summary>What the copy of a map at one of its stages is built from.</summary>
/// <param name="World">The map as it stood then.</param>
/// <param name="Number">The number of the copy in its row, counted from 1.</param>
/// <param name="Stage">The name of the stage.</param>
public sealed record StageCopySettings(VoxelWorld World, int Number, string Stage);
