using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Build.Composition.Boards;

namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>One place a walk starts or ends: the marker's id, the owner a finding highlights for it, and the cell
/// it stands on, or null where the walkable ground has no cell within reach of it.</summary>
public sealed record BoardMarker(string Id, string Owner, (int X, int Z)? Cell);

/// <summary>
/// What the distance terms walk: one team's own ground and the build cells beside it, in cells answering in
/// blocks, and the authored team's spawns and wools seated on it. The walks between them are a team's own, so
/// its image of the board is the ground they take. Each ground source states its own.
/// </summary>
public sealed record BoardWalks(WalkGround Ground, IReadOnlyList<BoardMarker> Spawns, IReadOnlyList<BoardMarker> Wools);
