using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Lay;
using System.Text;
using System.Text.Json;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Render;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>Asks the build's rules of every column before a thing is placed.</summary>
public static class PlacementQuestion
{
    /// <summary>The widest footprint of a kind that may be asked about.</summary>
    public const int WidestFootprint = 32;

    /// <summary>The most courses a kind may be asked to rise.</summary>
    public const int MostRise = 64;

    private const int Canonical = 100;
    private const string May = ".";

    /// <summary>What a word names: a thing of one kind, with the form it is built in.</summary>
    /// <param name="Word">The word asked.</param>
    /// <param name="Kind">Its kind, one of <see cref="KeptColumns.Kinds"/>.</param>
    /// <param name="Prop">The prop built, or null for a kind alone.</param>
    /// <param name="Id">The id of the prop asked about, or null.</param>
    /// <param name="Width">The footprint along x, where the form has none.</param>
    /// <param name="Depth">The footprint along z.</param>
    /// <param name="Rise">The courses a kind alone rises.</param>
    public sealed record Thing(string Word, string Kind, PlacedProp? Prop, string? Id, int Width, int Depth, int Rise)
    {
        /// <summary>The name of the recipe it is built from, or null.</summary>
        public string? Recipe => Prop switch
        {
            TreeProp { StyleKey.Length: > 0 } tree => tree.StyleKey,
            BoulderProp { StyleKey.Length: > 0 } boulder => boulder.StyleKey,
            HouseProp { StyleKey.Length: > 0 } house => house.StyleKey,
            RecipeProp { StyleKey.Length: > 0 } stated => stated.StyleKey,
            _ => Id is null && Prop is not null ? Word : null,
        };
    }

    /// <summary>One rule that refuses columns, by the letter the rows mark them with.</summary>
    /// <param name="Letter">The mark in the rows.</param>
    /// <param name="Rule">The rule's name, the same one a complaint has.</param>
    /// <param name="Columns">How many columns.</param>
    /// <param name="Declines">Whether the build declines it there, not only complains.</param>
    /// <param name="Lines">The lines saying it, where any do.</param>
    public sealed record Refusing(char Letter, string Rule, int Columns, bool Declines, IReadOnlyList<PlacementRuleJson> Lines);

    /// <summary>The answer: a mark for every column, what the letters refuse and what was not asked.</summary>
    /// <param name="Board">The columns the rows cover.</param>
    /// <param name="Thing">What was asked about.</param>
    /// <param name="Rows">The marks, a string for each z.</param>
    /// <param name="Stands">How many columns are a dot.</param>
    /// <param name="Lines">The letters, the most columns first.</param>
    /// <param name="Unasked">The rules the answer does not ask.</param>
    public sealed record Answer(ColumnRect Board, Thing Thing, IReadOnlyList<string> Rows, int Stands,
        IReadOnlyList<Refusing> Lines, IReadOnlyList<Finding> Unasked);

    /// <summary>The words <c>for</c> reads on a layout: kinds, styles and ids.</summary>
    public static IReadOnlyList<string> Words(DressingDoc doc) =>
    [
        .. KeptColumns.Kinds, .. doc.Styles.Where(style => KindOfStyle(style.Value) is not null).Select(style => style.Key),
        .. doc.Props.Where(prop => prop.Id.Length > 0 && KeptColumns.Kinds.Contains(PlacedProp.PieceOf(prop))).Select(prop => prop.Id),
    ];

    /// <summary>What <paramref name="word"/> names on a layout: a kind, else the id of a prop, else a style; null for none.</summary>
    public static Thing? Named(DressingDoc doc, string word, int? width, int? depth, int? rise)
    {
        var across = Math.Clamp(width ?? 1, 1, WidestFootprint);
        var down = Math.Clamp(depth ?? width ?? 1, 1, WidestFootprint);
        if (KeptColumns.Kinds.Contains(word))
        {
            var rises = rise ?? (word == PieceKinds.House ? RiseOf(new HouseStyle(), across, down) : word == PieceKinds.Chest ? 1 : 6);
            return new Thing(word, word, null, null, across, down, Math.Clamp(rises, 1, MostRise));
        }
        if (doc.Props.FirstOrDefault(prop => prop.Id == word && KeptColumns.Kinds.Contains(PlacedProp.PieceOf(prop))) is { } placed)
            return new Thing(word, PlacedProp.PieceOf(placed), placed, placed.Id, across, down, 0);
        return doc.Styles.TryGetValue(word, out var style) && KindOfStyle(style) is { } kind
            ? new Thing(word, kind, PropOf(style), null, across, down, 0) : null;
    }

    /// <summary>Those of <c>width</c>, <c>depth</c> and <c>rise</c> stated that <paramref name="thing"/> does not read.</summary>
    public static IReadOnlyList<string> Unread(Thing thing, int? width, int? depth, int? rise)
    {
        if (thing.Prop is null) return [];
        var sized = thing.Id is null && thing.Kind == PieceKinds.House;
        List<string> unread = [];
        if (width is not null && !sized) unread.Add("width");
        if (depth is not null && !sized) unread.Add("depth");
        if (rise is not null) unread.Add("rise");
        return unread;
    }

    /// <summary>The courses a house laid on empty ground rises; <see cref="SiteLevel.Limit"/> where its walls leave no room inside.</summary>
    public static int RiseOf(HouseStyle style, int width, int depth)
    {
        var laid = HouseStamper.Stamp(new StatedHouse(new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), -1, style));
        var courses = laid.Walk(default).SelectMany(owned => owned.Part.Blocks).Where(block => block.Id != Blocks.Air).Select(block => block.Y + 1).ToList();
        return courses.Count == 0 ? SiteLevel.Limit(style) : courses.Max();
    }

    /// <summary>The answer on a built layout, for a thing <see cref="Named"/> gave.</summary>
    public static Answer Ask(BuiltWorld built, string layoutJson, Thing thing)
    {
        var fold = DressingScope.SymmetryOf(layoutJson);
        var ground = built.SurfaceFor(thing.Prop?.Layer);
        var record = ReaderTable.Before(built.Provenance, thing.Kind);
        if (thing.Id is { } own) record = record.Only(step => (step.Piece.Kind, step.Piece.Unit) != (thing.Kind, own));
        var space = new Space(record, built.World, Regions: RegionsFor(built, record, thing), Surface: ground);
        var lines = DressingScope.DocOf(layoutJson).Placement;
        var counting = PlacementRules.For(thing.Kind, thing.Prop is RecipeProp of ? StatedRecipes.UseOf(of.Style.Label) : null, thing.Id, thing.Recipe, lines);
        var asking = new Asking(built, space, fold, thing, counting, lines, DressingScope.StackWaterOf(layoutJson));
        var board = ground.Count == 0 ? ColumnRect.FromSize(0, 0, 0, 0) : ColumnRect.Around(ground.Keys);
        var refusals = new Dictionary<Column, string>();
        foreach (var column in board.Cells().Where(ground.ContainsKey))
            if (asking.Refuses(column) is { } rule) refusals[column] = rule;

        var counted = refusals.Values.GroupBy(rule => rule).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).ToList();
        var letters = counted.Index().ToDictionary(at => at.Item.Key, at => (char)('a' + at.Index));
        var rows = Enumerable.Range(0, board.Depth).Select(row => new string([.. Enumerable.Range(0, board.Width).Select(across =>
        {
            var column = ((Column)(board.MinX, board.MinZ)).Shifted(across, row);
            return !ground.ContainsKey(column) ? ' ' : refusals.TryGetValue(column, out var stop) ? letters[stop] : May[0];
        })])).ToList();
        var told = counted.Select(group => new Refusing(letters[group.Key], group.Key, group.Count(), Declines(group.Key, lines), Saying(group.Key, lines))).ToList();
        return new Answer(board, thing, rows, ground.Count - refusals.Count, told, Unasked(thing, counting, DressingScope.DocOf(layoutJson)));
    }

    /// <summary>The answer as characters: the picture, then each letter with its rule, its columns and its lines.</summary>
    public static string Render(Answer answer)
    {
        var text = new StringBuilder();
        var thing = answer.Thing;
        var size = thing.Prop is null ? $", footprint {thing.Width}x{thing.Depth}, {Wording.Count(thing.Rise, "course")} over the ground" : "";
        text.Append($"PLACEMENT  {thing.Word} ({thing.Kind}){size}  1 char = 1 block  x {answer.Board.MinX}..{answer.Board.LastX} across, z {answer.Board.MinZ}..{answer.Board.LastZ} down\n");
        text.Append($"KEY  {May} it may stand  space void  a letter the first rule that refuses it\n");
        text.Append($"COLUMN  {(thing.Id is null && thing.Prop is null ? "the lowest corner of the footprint" : thing.Kind == PieceKinds.House ? "the lowest corner of the walls" : "the x and z written into the thing")}\n");
        TextGrid.Frame(text, answer.Board.MinX, answer.Board.MinZ, answer.Board.Width, answer.Board.Depth, 1, (column, row) => answer.Rows[row][column]);
        text.Append($"stands {answer.Stands}\n");
        foreach (var line in answer.Lines)
        {
            text.Append($"{line.Letter}  {line.Rule}  {Wording.Count(line.Columns, "column")}, {(line.Declines ? "declines" : "complains")}\n");
            foreach (var said in line.Lines) text.Append($"     {JsonSerializer.Serialize(said)}\n");
        }
        foreach (var finding in answer.Unasked) text.Append($"{finding.Line}\n");
        return text.ToString();
    }

    private static IReadOnlyList<PlacementRuleJson> Saying(string rule, IReadOnlyList<PlacementRuleJson>? map) =>
        map?.Where(line => line.Id == rule && !PlacementRules.Fixed.Contains(rule)).ToList() is { Count: > 0 } own
            ? own : [.. PlacementRules.All.Except(PlacementRules.Cover).Where(line => line.Id == rule)];

    private static bool Declines(string rule, IReadOnlyList<PlacementRuleJson>? map)
    {
        var own = map?.LastOrDefault(line => line.Id == rule && !PlacementRules.Fixed.Contains(rule));
        if (own?.Verdict == PlacementRules.Complaint) return false;
        return CriteriaCatalogue.All.FirstOrDefault(criterion => criterion.Name == rule) is not { } named
            || (named.Verdict == Severity.Decline && (named.Alias is null || RulePolicy.Enforces(named.Alias)));
    }

    private static IReadOnlyList<Finding> Unasked(Thing thing, CountingLines counting, DressingDoc dressing)
    {
        var later = counting.Lines.Where(line => (line.Masks ?? []).Any(mask => mask.Of is { } of && PlacedLater(dressing, of, thing.Kind))).Select(line => line.Id).ToArray();
        Finding[] blind = later.Length == 0 ? []
            : [Finding.NotAsked($"{string.Join(", ", later)} keeps off a thing placed later, which only the finished map is judged by", later)];
        string[] still = thing.Kind switch
        {
            PieceKinds.House => [.. new[] { DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround }.Select(RuleNames.NameOf)],
            PieceKinds.Tree => [.. new[] { LossCriteria.TreeKeepsItsTrunk, LossCriteria.TrunkOverGround, LossCriteria.TreeKeepsItsCrown, LossCriteria.TreeKeepsItsFoot }.Select(criterion => criterion.Name)],
            PieceKinds.Boulder or PieceKinds.Object => [LossCriteria.PropKeepsItsBlocks.Name],
            _ => [],
        };
        still = [.. still, .. counting.Lines.Where(line => line.Parts is not null && !still.Contains(line.Id)).Select(line => line.Id)];
        return still.Length == 0 ? blind
            : [.. blind, Finding.NotAsked($"the build may still decline a column marked {May} under {string.Join(", ", still)}, and a thing placed there can push out one placed later", still)];
    }

    private static bool PlacedLater(DressingDoc dressing, string word, string kind)
    {
        var other = PieceKinds.All.Contains(word) ? [word]
            : dressing.Props.Where(prop => prop.Id == word || PropPieces.RecipeOf(prop) == word).Select(PlacedProp.PieceOf).ToList();
        return ReaderTable.PlaceOfProp(kind) is { } place && other.Any(each => ReaderTable.PlaceOfProp(each) is { } after && after > place);
    }

    private static IReadOnlyDictionary<string, Columns> RegionsFor(BuiltWorld built, WorldProvenance record, Thing thing)
    {
        var regions = built.Regions ?? DressingScope.Regions(built.Standing, built.Shells);
        if (thing.Prop is not RecipeProp { Room: { } room }) return regions;
        var rooms = built.Provenance.Pieces.Where(piece => piece.Id.Unit == thing.Id).Select(piece => piece.Parent).OfType<PieceId>().ToHashSet();
        return rooms.Count == 0 ? regions : Questions.BesideItsRooms(record, built.Standing, regions, rooms);
    }

    private static string? KindOfStyle(PropStyle style) => style switch
    {
        TreeStyle => PieceKinds.Tree,
        BoulderStyle => PieceKinds.Boulder,
        HouseStyleRef => PieceKinds.House,
        RecipeStyle stated when KeptColumns.Kinds.Contains(StatedRecipes.KindOf(stated.Label)) => StatedRecipes.KindOf(stated.Label),
        _ => null,
    };

    private static PlacedProp PropOf(PropStyle style) => style switch
    {
        TreeStyle tree => new TreeProp { Style = tree },
        BoulderStyle boulder => new BoulderProp { Style = boulder },
        HouseStyleRef house => new HouseProp { Style = house.Shell },
        RecipeStyle stated => new RecipeProp { Style = stated },
        _ => throw new ArgumentException("no thing is built from this style", nameof(style)),
    };

    private sealed record Form(IReadOnlyList<Column> Foot, int Top, int Over, IReadOnlyDictionary<Column, CourseSet> Blocks);

    private sealed class Asking(BuiltWorld built, Space space, Fold fold, Thing thing, CountingLines counting, IReadOnlyList<PlacementRuleJson>? lines, StackedWater? stacked)
    {
        private AskedMasks? masks;
        private readonly Dictionary<int, Func<Column, int?, Criterion?>> stops = [];
        private readonly Dictionary<object, Form> forms = [];
        private Dictionary<Column, CourseSet>? trees;
        private int? houseRise;

        private IReadOnlyDictionary<Column, int> Ground => space.Surface!;

        private bool Raised => thing.Prop is IStatedHeight { Height.Raised: true };

        public string? Refuses(Column column)
        {
            if (thing.Kind == PieceKinds.House) return RefusesHouse(column);
            var form = FormFor(column);
            var aloft = thing.Prop is IPointPlacement { Course: not null };
            var copies = Frames(column).Select(frame => Copy(form, frame, aloft)).ToList();
            var chestAt = thing.Prop is ChestProp { Course: { } course } ? course : (int?)null;
            if (chestAt is { } under && copies.Any(copy => copy.Blocks.Keys.Any(cell => space.Record.BlockAt(cell.X, under - 1, cell.Z) is null)))
                return ChestCriteria.ChestOnABlock.Name;
            for (var at = 0; at < copies.Count; at++)
            {
                var (foot, from, top, blocks) = copies[at];
                if (!aloft && foot.Any(cell => !Ground.ContainsKey(cell))) return PropCriteria.PropOverGround.Name;
                var held = foot.Except(copies.Skip(at + 1).SelectMany(later => later.Foot));
                if (KeptColumns.First(StopsFor(Math.Max(1, top - from + 1)), held, from) is { } stopped && !(aloft && stopped == PropCriteria.PropOverGround))
                    return stopped.Name;
                if (Masked(foot, from, top) is { } line)
                    return line;
                if (thing.Kind == PieceKinds.Tree && thing.Prop is not null && Touches(blocks, copies.Where((_, other) => other != at).Select(other => other.Blocks)))
                    return TreeCriteria.TreesApart.Name;
            }
            if (chestAt is { } taken && copies.Any(copy => copy.Blocks.Keys.Any(cell => space.Record.BlockAt(cell.X, taken, cell.Z) is not null)))
                return LossCriteria.ChestInAFreePlace.Name;
            return thing.Kind == PieceKinds.Tree && copies.Any(copy => !OnSoil(copy.Foot)) ? TreeCriteria.TreeOnSoil.Name : null;
        }

        private (Column[] Foot, int From, int Top, Dictionary<Column, CourseSet> Blocks) Copy(Form form, Frame frame, bool aloft)
        {
            var foot = form.Foot.Select(cell => (Column)frame.ToMap(cell)).ToArray();
            var lowest = foot.Where(Ground.ContainsKey).Select(cell => Ground[cell]).DefaultIfEmpty(Placer.NoGround).Min();
            var course = thing.Prop is IPointPlacement { Course: { } stated } && thing.Kind is PieceKinds.Object or PieceKinds.Chest
                ? stated : Lowest(foot) + form.Over;
            var top = course + form.Top;
            var blocks = form.Blocks.ToDictionary(block => (Column)frame.ToMap(block.Key), block => block.Value.Shifted(course - Canonical));
            return (foot, Raised && blocks.Count > 0 ? blocks.Values.Min(courses => courses.Lowest) : aloft ? Math.Min(course, top) : Math.Min(lowest, top), top, blocks);
        }

        private string? Masked(IEnumerable<Column> foot, int from, int to)
        {
            masks ??= new AskedMasks(thing.Prop is IPointPlacement { Course: not null } ? counting.Aloft : counting.Masked, Ground, new MaskSurroundings(built.World, fold.Canonical, null, space.Record,
                (id, parts) => PiecePlaces.Of(space.Record, built.Enclosures ?? [], stacked, id, parts),
                (named, parts, seen, lowest) => PiecePlaces.Stands(space.Record, built.World, space.Regions, built.Enclosures ?? [], stacked, named, parts, seen, lowest)));
            var columns = foot.ToList();
            foreach (var cell in columns)
                if (masks.Stops(cell, from, to, Raised) is var (line, _)) return line.Id;
            foreach (var cell in columns)
                if (masks.Warns(cell, from, to, Raised) is [var (line, _), ..]) return line.Id;
            return null;
        }

        private string? RefusesHouse(Column column)
        {
            var plan = PlanAt(column);
            if (plan is null) return null;
            var style = (thing.Prop as HouseProp)?.Style ?? new HouseStyle();
            var plans = Frames(column, plan).ToList();
            var walls = plans.Select(at => at.Cells.Select(cell => (Column)cell).ToList()).ToList();
            var lowest = walls.SelectMany(cells => cells).Where(Ground.ContainsKey).Select(cell => Ground[cell]).DefaultIfEmpty(Placer.NoGround).Min();
            var rise = houseRise ??= thing.Prop is null ? thing.Rise : RiseOf(style, plan.Bounds.Width, plan.Bounds.Depth);
            foreach (var cells in walls)
            {
                if (cells.Any(cell => !Ground.ContainsKey(cell))) return PropCriteria.PropOverGround.Name;
                if (KeptColumns.First(StopsFor(rise, counting.Walls), cells, lowest) is { } wall) return wall.Name;
            }
            foreach (var at in plans)
            {
                var covered = at.Wings.SelectMany(wing => HouseStamper.StampedCells(wing.Rect, style).Cells()).Select(cell => (Column)cell).ToList();
                if (KeptColumns.First(StopsFor(rise, counting.Eaves), covered, lowest) is { } eaves) return eaves.Name;
            }
            foreach (var cells in walls)
            {
                var (low, high, bare) = SiteLevel.Read(Ground, cells);
                if (bare is null && low != int.MaxValue && Buried(plans[walls.IndexOf(cells)], style, high - low)) return SlopeCriteria.HouseNotBuried.Name;
            }
            return Masked(walls.SelectMany(cells => cells), lowest, lowest + rise - 1);
        }

        private readonly Dictionary<int, bool> buried = [];

        private bool Buried(BuildingPlan plan, HouseStyle style, int rise) => buried.TryGetValue(rise, out var known)
            ? known : buried[rise] = HouseSite.Fails(SlopeCriteria.HouseNotBuried, plan, style, thing.Word, Ground) is not null;

        private readonly Dictionary<(int, int), Func<Column, int?, Criterion?>> houseStops = [];

        private Func<Column, int?, Criterion?> StopsFor(int height, IReadOnlyList<Criterion> among)
        {
            var key = (height, among.Any(row => row.Name == PropCriteria.PropOffChest.Name) ? 1 : 0);
            if (!houseStops.TryGetValue(key, out var found)) houseStops[key] = found = KeptColumns.Stops(space, thing.Kind, height, among);
            return found;
        }

        private Func<Column, int?, Criterion?> StopsFor(int height)
        {
            if (!stops.TryGetValue(height, out var found)) stops[height] = found = KeptColumns.Stops(space, thing.Kind, height, counting.Rows, Raised);
            return found;
        }

        private IEnumerable<Frame> Frames(Column column)
        {
            var turn = thing.Prop is IPointPlacement point && thing.Id is not null ? Turns.Quarters(point.Turn / 90) : default;
            var frame = new Frame(column, turn);
            return PropPieces.Copies(thing.Prop, frame, fold);
        }

        private IEnumerable<BuildingPlan> Frames(Column column, BuildingPlan plan)
        {
            var middle = new Frame(plan.Bounds.Centre);
            var copies = thing.Prop is null or HouseProp ? PropPieces.Copies(null, middle, fold) : [middle];
            return copies.Select(image => plan.CarriedBy(middle.Inverse().Then(image)));
        }

        private BuildingPlan? PlanAt(Column column)
        {
            if (thing.Prop is HouseProp house && house.Plan() is { } authored)
                return authored.CarriedBy(new Frame(new Column(authored.Bounds.MinX, authored.Bounds.MinZ).OffsetTo(column)));
            return new BuildingPlan(ColumnRect.FromSize(column.X, column.Z, thing.Width, thing.Depth));
        }

        private int Lowest(IReadOnlyList<Column> foot)
        {
            var wade = thing.Prop is not null && PropPieces.WritesOf(thing.Prop, lines) == Writes.Wade;
            var courses = foot.Where(Ground.ContainsKey).Select(cell => wade ? StandingWater.BedUnder(built.World, cell.X, Ground[cell], cell.Z) : Ground[cell]).ToList();
            return courses.Count == 0 ? Placer.NoGround : courses.Min();
        }

        private Form FormFor(Column column)
        {
            if (thing.Prop is null)
            {
                var rect = ColumnRect.FromSize(0, 0, thing.Width, thing.Depth).Cells().Select(cell => (Column)cell).ToList();
                return new Form(rect, thing.Rise - 1, 0, new Dictionary<Column, CourseSet>());
            }
            object key = thing.Prop is BoulderProp ? SurfaceGradient.Rise(Ground, column.X, column.Z) : thing.Prop;
            if (forms.TryGetValue(key, out var known)) return known;
            return forms[key] = Built(column);
        }

        private Form Built(Column column)
        {
            var prop = thing.Prop!;
            var stamp = prop switch
            {
                TreeProp tree => TreeRecipe.Build(new(tree.Style, tree.Seed)),
                BoulderProp boulder => BoulderRecipe.Build(new(boulder.Style, boulder.Seed, SurfaceGradient.Rise(Ground, column.X, column.Z))),
                RecipeProp stated => StatedRecipe.Build(stated.Style),
                ChestProp chest => ChestRecipe.Build(new ChestSettings(chest.Items, Lid: false, OnGround: chest.Course is null)),
                _ => throw new InvalidOperationException($"{thing.Kind} is not built at one point"),
            };
            var piece = new Piece(new PieceId(thing.Kind, "asked", 0), new Placement(default, new Height.Absolute(Canonical), Writes.Yield), Settings: prop);
            var seat = new PropSite(prop, new ReadyPiece(stamp, piece));
            var blocks = seat.Wanted.Where(at => at.Block.Id != Blocks.Air).GroupBy(at => new Column(at.Block.X, at.Block.Z))
                .ToDictionary(at => at.Key, at => at.Aggregate(default(CourseSet), (all, block) => all.With(block.Block.Y)));
            var top = seat.Wanted.Count == 0 ? 0 : seat.Wanted.Max(at => at.Block.Y) - Canonical;
            return new Form(Questions.FootOf(seat), top, (prop as RecipeProp)?.Height is Height.Area area ? area.Difference : 0, blocks);
        }

        private bool OnSoil(IReadOnlyList<Column> foot)
        {
            var soil = BlockGroups.Named(BlockGroups.RootingSoil)!;
            var courses = foot.Where(cell => Ground.GetValueOrDefault(cell) > 0).Distinct()
                .ToDictionary(cell => cell, cell => CourseSet.Span(Ground[cell], Ground[cell]));
            var ring = GroupShare.InsideTheRim(GroupShare.Beside(built.World, built.Provenance, courses, bare: true), Rooting, Ground);
            return ring.Count > 0 && ring.Count(Rooting) >= TreeCriteria.SoilLeast * ring.Count;

            bool Rooting(BlockRead block) => soil.Holds(block.Id, block.Data);
        }

        private bool Touches(Dictionary<Column, CourseSet> blocks, IEnumerable<Dictionary<Column, CourseSet>> others)
        {
            trees ??= NearTrees();
            foreach (var (column, courses) in blocks)
            {
                if (trees.TryGetValue(column, out var near) && !near.Intersect(courses).IsEmpty) return true;
                foreach (var other in others)
                    if (!Around(other, column).Intersect(courses).IsEmpty) return true;
            }
            return false;
        }

        private static CourseSet Around(IReadOnlyDictionary<Column, CourseSet> blocks, Column column)
        {
            var here = blocks.GetValueOrDefault(column);
            var near = here.Union(here.Up()).Union(here.Down());
            return column.Beside().Aggregate(near, (all, side) => all.Union(blocks.GetValueOrDefault(side)));
        }

        private Dictionary<Column, CourseSet> NearTrees()
        {
            var held = new Dictionary<Column, CourseSet>();
            var surface = ColumnRect.Around(Ground.Keys).Grown(WidestFootprint);
            foreach (var column in surface.Cells())
                foreach (var piece in space.Record.StackAt(column.X, column.Z))
                    if (piece.Piece.Kind == PieceKinds.Tree) held[column] = held.GetValueOrDefault(column).Union(piece.Courses);
            return held.Keys.SelectMany(column => column.Beside().Prepend(column)).Distinct().ToDictionary(column => column, column => Around(held, column));
        }
    }
}
