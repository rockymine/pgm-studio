using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Build.Render;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>One artefact of a built ground and the build step that last laid the ground under it.</summary>
public sealed record LaidArtefact(GroundArtefact Artefact, string Kind, string LaidBy)
{
    /// <summary>The y of the top block at the artefact's middle cell: the surface is the first air course, so
    /// one under it, the block <c>column</c> names first.</summary>
    public int Y => Artefact.Top - 1;
}

/// <summary>
/// The small-scale artefacts of a built board's ground (<see cref="GroundArtefacts"/>), each named by the build
/// step that last laid the ground at its middle cell: a <c>shape</c>, a <c>modifier</c>, a <c>fix</c>, an <c>enclose</c> part,
/// or <c>shapes</c> for ground no single shape took. A seam is named by the step on each side of it. A column a
/// structure or a prop claims is not ground to it.
/// </summary>
public sealed record GroundArtefactRead(int Columns, IReadOnlyList<LaidArtefact> Found)
{
    /// <summary>What each kind is, in a phrase, keyed by its word.</summary>
    public static readonly IReadOnlyDictionary<string, string> Meaning = new Dictionary<string, string>
    {
        [ArtefactKinds.Hole] = "lower than all four neighbours; a player is stuck in it",
        [ArtefactKinds.LoneBlock] = "higher than all eight neighbours",
        [ArtefactKinds.SpurTip] = "higher than three of four neighbours: a spur's tip",
        [ArtefactKinds.Indent] = "lower than three of four neighbours: a notch in an edge",
        [ArtefactKinds.Ridge] = "a line one block wide standing up",
        [ArtefactKinds.Trench] = "a groove one block wide",
        [ArtefactKinds.Finger] = "a raised arm one or two blocks wide",
        [ArtefactKinds.Gully] = "a sunk arm one or two blocks wide",
        [ArtefactKinds.StraightEdge] = $"a terrace edge keeping one line for {GroundArtefacts.StraightRun} blocks or more",
        [ArtefactKinds.EvenStairs] = $"{GroundArtefacts.StairTreads}+ equal treads, {GroundArtefacts.StairShortestTread}+ long",
        [ArtefactKinds.Seam] = $"a step over {Step.MaxWalk} where two build steps' ground meets",
        [ArtefactKinds.Lip] = $"a drop of {GroundArtefacts.LipDrop}+ the ground on both sides does not lead into",
        [ArtefactKinds.FlatFace] = $"a flat's rim with ground {GroundArtefacts.FaceRise}+ above or below it",
    };

    /// <summary>The word a kind is served under.</summary>
    public static string Word(GroundArtefactKind kind) => kind switch
    {
        GroundArtefactKind.Hole => ArtefactKinds.Hole,
        GroundArtefactKind.LoneBlock => ArtefactKinds.LoneBlock,
        GroundArtefactKind.SpurTip => ArtefactKinds.SpurTip,
        GroundArtefactKind.Indent => ArtefactKinds.Indent,
        GroundArtefactKind.Ridge => ArtefactKinds.Ridge,
        GroundArtefactKind.Trench => ArtefactKinds.Trench,
        GroundArtefactKind.Finger => ArtefactKinds.Finger,
        GroundArtefactKind.Gully => ArtefactKinds.Gully,
        GroundArtefactKind.StraightEdge => ArtefactKinds.StraightEdge,
        GroundArtefactKind.Seam => ArtefactKinds.Seam,
        GroundArtefactKind.Lip => ArtefactKinds.Lip,
        GroundArtefactKind.FlatFace => ArtefactKinds.FlatFace,
        _ => ArtefactKinds.EvenStairs,
    };

    /// <summary>The artefacts of <paramref name="surface"/>, each attributed through <paramref name="provenance"/>.</summary>
    public static GroundArtefactRead Of(IReadOnlyDictionary<(int X, int Z), int> surface, WorldProvenance provenance)
    {
        var laying = provenance.Steps.Where(step => step.OfTheGround).ToList();
        string LaidBy((int X, int Z) cell)
        {
            for (var index = laying.Count - 1; index >= 0; index--)
                if (laying[index].Courses.ContainsKey(cell) || laying[index].Removed.ContainsKey(cell)) return laying[index].Stage;
            return "-";
        }
        var topOnGround = HeightDifference.TopOnGround(provenance);
        var found = GroundArtefacts.Find(surface,
            (x, z) => topOnGround(x, z)?.OfTheGround is not false,
            (x, z) => LaidBy((x, z)) is var stage and not "-" ? stage : null);
        return new GroundArtefactRead(surface.Count,
            [.. found.Select(artefact => new LaidArtefact(artefact, Word(artefact.Kind), LaidBy(artefact.At)))]);
    }

    /// <summary>The read narrowed to the artefacts whose middle cell lies in a box and whose kind is asked for.</summary>
    public GroundArtefactRead Where((int MinX, int MinZ, int MaxX, int MaxZ)? box, IReadOnlySet<string>? kinds)
        => this with
        {
            Found = [.. Found.Where(laid => (kinds is null || kinds.Contains(laid.Kind))
                && (box is not { } inside || laid.Artefact.At.X >= inside.MinX && laid.Artefact.At.X <= inside.MaxX
                    && laid.Artefact.At.Z >= inside.MinZ && laid.Artefact.At.Z <= inside.MaxZ))],
        };

    /// <summary>The read as text: how many of each kind and over how many cells, how many each build step laid,
    /// then the artefacts one per line, kind by kind and largest first, at most <paramref name="limit"/>.</summary>
    public string Text(string name, int limit)
    {
        var written = new StringBuilder();
        written.AppendLine($"=== artefacts of {name}: {Found.Count} over {Columns} ground columns ===");
        written.AppendLine($"     {"kind",-14} {"found",6} {"cells",6}  what it is");
        foreach (var kind in ArtefactKinds.All)
        {
            var ofKind = Found.Where(laid => laid.Kind == kind).ToList();
            written.AppendLine($"     {kind,-14} {ofKind.Count,6} {ofKind.Sum(laid => laid.Artefact.Cells.Count),6}  {Meaning[kind]}");
        }

        var steps = Found.GroupBy(laid => laid.LaidBy).OrderByDescending(group => group.Count()).ToList();
        written.AppendLine($"=== by the step that laid them: {steps.Count} ===");
        written.AppendLine($"     {"step",-28} {"found",6}  " + string.Join(" ", ArtefactKinds.All.Select(Short)));
        foreach (var step in steps)
            written.AppendLine($"     {step.Key,-28} {step.Count(),6}  "
                + string.Join(" ", ArtefactKinds.All.Select(kind => $"{step.Count(laid => laid.Kind == kind)}".PadLeft(Short(kind).Length))));

        var shown = Found.Take(Math.Max(0, limit)).ToList();
        written.AppendLine($"=== artefacts: {shown.Count} of {Found.Count} ===");
        written.AppendLine($"     {"kind",-14} {"at (x, y, z)",-18} {"cells",5}  {"x",-11} {"z",-11} {"size",4}  laid by");
        foreach (var laid in shown)
        {
            var artefact = laid.Artefact;
            written.AppendLine($"     {laid.Kind,-14} {$"({artefact.At.X}, {laid.Y}, {artefact.At.Z})",-18} "
                + $"{artefact.Cells.Count,5}  {$"{artefact.MinX}..{artefact.MaxX}",-11} {$"{artefact.MinZ}..{artefact.MaxZ}",-11} "
                + $"{artefact.Measure,4}  {laid.LaidBy}{(artefact.Beside is { } beside ? $" against {beside}" : "")}");
        }
        return written.ToString();

        static string Short(string kind) => kind switch
        {
            ArtefactKinds.LoneBlock => "lone", ArtefactKinds.SpurTip => "spur", ArtefactKinds.StraightEdge => "straight",
            ArtefactKinds.EvenStairs => "stairs", ArtefactKinds.FlatFace => "face", _ => kind,
        };
    }
}
