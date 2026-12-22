using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Footprint;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>The ground a walk runs over on a scanned board, and what is left of a ground for one team.</summary>
public static class WorldWalk
{
    /// <summary>The ground a walk runs over on a scanned board.</summary>
    /// <param name="segments">The scanned columns, or null for a board without a scan.</param>
    /// <param name="over">The columns the walk covers.</param>
    /// <param name="breakable">Whether a player may break blocks in a column.</param>
    /// <param name="granted">Every column a player may build across.</param>
    public static WalkGround Ground(SegmentIndex? segments, ColumnRect over, Func<(int X, int Z), bool> breakable,
        IEnumerable<(int X, int Z)> granted)
    {
        var places = new HashSet<WalkPlace>();
        var clear = new Dictionary<WalkPlace, int>();
        var floor = new Dictionary<(int X, int Z), int>();
        if (segments is not null)
            foreach (var (x, z, top, room) in segments.StandingTops(breakable))
            {
                var place = new WalkPlace(x, z, top);
                places.Add(place);
                if (room != int.MaxValue) clear[place] = room;
                if (!floor.TryGetValue(place.Cell, out var lowest) || top < lowest) floor[place.Cell] = top;
            }

        // Two filters, and each rules out something the other cannot see. The cleaned base footprint drops a
        // build floating over void, whose storeys must not pose as free standing-ground over nothing, unless it is
        // built out from the ground and walked onto (Attached). The standing surfaces drop a column with nowhere
        // in it to stand.
        var standable = new HashSet<(int X, int Z)>();
        if (segments is not null)
        {
            var (grounded, floating) = IslandDetector.SplitBase(segments.BaseColumns());
            standable.UnionWith(grounded.Where(floor.ContainsKey));
            Attach(standable, floating, places);
        }
        var ground = new HashSet<WalkPlace>(places.Where(place => standable.Contains(place.Cell)));

        // A cell is bridgeable only where the map GRANTS building — a build zone the author drew, or a
        // permission somebody can satisfy. Ground that is merely editable because nothing forbids it is not
        // a grant: reading it as one makes every cell outside every rule crossable, and a board then walks
        // over void nobody can bridge.
        var open = new HashSet<(int X, int Z)>(granted.Where(cell => !standable.Contains(cell)));
        var bridgeable = WalkGround.Levelled(open, floor);
        return new WalkGround(ground, bridgeable, over, 1, null, clear, WalkGround.ByCell(segments?.Lifts))
            { Jumps = true, Solid = segments?.Spans() };
    }

    private static void Attach(HashSet<(int X, int Z)> standable, List<Columns> floating,
        HashSet<WalkPlace> places)
    {
        var tops = places.GroupBy(place => place.Cell).ToDictionary(group => group.Key, group => group.Select(place => place.Y).ToList());
        for (var joined = true; joined;)
        {
            joined = false;
            foreach (var mass in floating.ToList())
            {
                if (!mass.Any(cell => cell.Beside(Neighbours.Eight).Any(next => standable.Contains(next) && Meet(cell, next)))) continue;
                standable.UnionWith(mass.Select(cell => (cell.X, cell.Z)).Where(tops.ContainsKey));
                floating.Remove(mass);
                joined = true;
            }
        }

        bool Meet((int X, int Z) a, (int X, int Z) b) =>
            tops.TryGetValue(a, out var ats) && tops.TryGetValue(b, out var bts)
            && ats.Any(at => bts.Any(bt => Math.Abs(at - bt) <= Step.MaxWalk));
    }

    /// <summary>The columns a walk over a scanned board covers: the document's regions and the ground the scan holds.</summary>
    /// <param name="regions">The columns round the document's regions, their margin included.</param>
    /// <param name="segments">The scanned columns, or null.</param>
    /// <param name="margin">The blocks added round the scanned ground.</param>
    public static ColumnRect Around(ColumnRect regions, SegmentIndex? segments, int margin)
    {
        if (segments is null) return regions;
        foreach (var columns in (ReadOnlySpan<HashSet<(int, int)>>)[segments.StandingColumns(), segments.Y0Columns()])
            if (columns.Count > 0) regions = regions.Around(ColumnRect.Around(columns).Grown(margin));
        return regions;
    }

    /// <summary>One team's own ground: the same walk with every place an <c>enter</c> rule bars it from taken
    /// out. A barred place is neither standable nor bridgeable — bridging onto it still puts the player there —
    /// and a team nothing bars gets the ground it was given back unchanged.
    ///
    /// <para>Narrowing a ground already built rather than building a second one is what lets a caller with
    /// several teams pay for the columns once. A marker is still snapped on the <b>shared</b> ground and
    /// looked up here: snapping on this one slides a barred objective sideways until it finds a cell the team
    /// may stand on, and reports the walk to that cell as the walk to the objective.</para></summary>
    public static WalkGround For(WalkGround shared, Dict? data, string? team)
    {
        var over = shared.Bounds;
        if (data is null || team is null || over.Width <= 0 || over.Depth <= 0) return shared;
        return EntryDenials.For(data, team, over) is { } barred ? Without(shared, barred.Bars) : shared;
    }

    /// <summary>The same walk with the places a question bars taken out of it — the storeys a team may not
    /// enter, or those less the one patch a caller is asking whether a player can walk up to.</summary>
    public static WalkGround Without(WalkGround shared, Func<WalkPlace, bool> barred)
        => shared.Narrowed(place => !barred(place));
}
