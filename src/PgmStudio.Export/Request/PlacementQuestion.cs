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
    /// <param name="Placed">The piece built, or null for a kind alone.</param>
    /// <param name="Id">The id of the piece asked about, or null.</param>
    /// <param name="Width">The footprint along x, where the form has none.</param>
    /// <param name="Depth">The footprint along z.</param>
    /// <param name="Rise">The courses a kind alone rises.</param>
    public sealed record AskedPiece(string Word, string Kind, PlacedPiece? Placed, string? Id, int Width, int Depth, int Rise)
    {
        /// <summary>The name of the recipe it is built from, or null.</summary>
        public string? Recipe => Placed switch
        {
            RecipedPiece { RecipeKey.Length: > 0 } stated => stated.RecipeKey,
            _ => Id is null && Placed is not null ? Word : null,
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
    /// <param name="Piece">What was asked about.</param>
    /// <param name="Rows">The marks, a string for each z.</param>
    /// <param name="Stands">How many columns are a dot.</param>
    /// <param name="Lines">The letters, the most columns first.</param>
    /// <param name="Unasked">The rules the answer does not ask.</param>
    public sealed record Answer(ColumnRect Board, AskedPiece Piece, IReadOnlyList<string> Rows, int Stands,
        IReadOnlyList<Refusing> Lines, IReadOnlyList<Finding> Unasked);

    /// <summary>The words <c>for</c> reads on a layout: kinds, styles and ids.</summary>
    public static IReadOnlyList<string> Words(DressingDoc doc) =>
    [
        .. KeptColumns.Kinds, .. doc.Recipes.Where(recipe => KindOfRecipe(recipe.Value, doc, recipe.Key) is not null).Select(recipe => recipe.Key),
        .. doc.Pieces.Where(placement => placement.Id.Length > 0 && KeptColumns.Kinds.Contains(PlacedPiece.PieceOf(placement))).Select(placement => placement.Id),
    ];

    /// <summary>What <paramref name="word"/> names on a layout: a kind, else the id of a piece, else a style; null for none.</summary>
    public static AskedPiece? Named(DressingDoc doc, string word, int? width, int? depth, int? rise)
    {
        var across = Math.Clamp(width ?? 1, 1, WidestFootprint);
        var down = Math.Clamp(depth ?? width ?? 1, 1, WidestFootprint);
        if (KeptColumns.Kinds.Contains(word))
        {
            var rises = rise ?? (word == PieceKinds.House ? RiseOf(new HouseStyle(), across, down) : word == PieceKinds.Chest ? 1 : 6);
            return new AskedPiece(word, word, null, null, across, down, Math.Clamp(rises, 1, MostRise));
        }
        if (doc.Pieces.FirstOrDefault(placement => placement.Id == word && KeptColumns.Kinds.Contains(PlacedPiece.PieceOf(placement))) is { } placed)
            return new AskedPiece(word, PlacedPiece.PieceOf(placed), placed, placed.Id, across, down, 0);
        return doc.Recipes.TryGetValue(word, out var recipe) && KindOfRecipe(recipe, doc, word) is { } kind
            ? new AskedPiece(word, StatedRecipes.KindOf(kind), PieceOf(recipe, kind), null, across, down, 0) : null;
    }

    /// <summary>Those of <c>width</c>, <c>depth</c> and <c>rise</c> stated that the piece does not read.</summary>
    public static IReadOnlyList<string> Unread(AskedPiece asked, int? width, int? depth, int? rise)
    {
        if (asked.Placed is null) return [];
        var sized = asked.Id is null && asked.Kind == PieceKinds.House;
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
    public static Answer Ask(BuiltWorld built, string layoutJson, AskedPiece asked)
    {
        var fold = DressingScope.SymmetryOf(layoutJson);
        var ground = built.SurfaceFor(asked.Placed?.Layer);
        var record = ReaderTable.Before(built.Provenance, asked.Kind);
        if (asked.Id is { } own) record = record.Only(step => (step.Piece.Kind, step.Piece.Unit) != (asked.Kind, own));
        var lines = DressingScope.DocOf(layoutJson).Placement;
        var space = new Space(record, built.World, Regions: RegionsFor(built, record, asked), Surface: ground) { Rules = StatedRule.About(PlacementRules.RulesOf(lines), asked.Kind, asked.Placed is RecipedPiece { Blocks: not null } said ? StatedRecipes.UseOf(said.StatedKind) : null, asked.Id, asked.Recipe) };
        var counting = PlacementRules.For(asked.Kind, asked.Placed is RecipedPiece { Blocks: not null } of ? StatedRecipes.UseOf(of.StatedKind) : null, asked.Id, asked.Recipe, lines);
        var asking = new Asking(built, space, fold, asked, counting, lines, DressingScope.StackWaterOf(layoutJson));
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
        return new Answer(board, asked, rows, ground.Count - refusals.Count, told, Unasked(asked, counting, DressingScope.DocOf(layoutJson)));
    }

    /// <summary>The answer as characters: the picture, then each letter with its rule, its columns and its lines.</summary>
    public static string Render(Answer answer)
    {
        var text = new StringBuilder();
        var asked = answer.Piece;
        var size = asked.Placed is null ? $", footprint {asked.Width}x{asked.Depth}, {Wording.Count(asked.Rise, "course")} over the ground" : "";
        text.Append($"PLACEMENT  {asked.Word} ({asked.Kind}){size}  1 char = 1 block  x {answer.Board.MinX}..{answer.Board.LastX} across, z {answer.Board.MinZ}..{answer.Board.LastZ} down\n");
        text.Append($"KEY  {May} it may stand  space void  a letter the first rule that refuses it\n");
        text.Append($"COLUMN  {(asked.Id is null && asked.Placed is null ? "the lowest corner of the footprint" : asked.Kind == PieceKinds.House ? "the lowest corner of the walls" : "the x and z the piece states")}\n");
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
        map?.Where(line => line.Id == rule).ToList() is { Count: > 0 } own
            ? own : [.. PlacementRules.All.Except(PlacementRules.Cover).Where(line => line.Id == rule)];

    private static bool Declines(string rule, IReadOnlyList<PlacementRuleJson>? map)
    {
        var own = map?.LastOrDefault(line => line.Id == rule);
        if (own?.Verdict == PlacementRules.Complaint) return false;
        return CriteriaCatalogue.All.FirstOrDefault(criterion => criterion.Name == rule) is not { } named
            || (named.Verdict == Severity.Decline && (named.Alias is null || RulePolicy.Enforces(named.Alias)));
    }

    private static IReadOnlyList<Finding> Unasked(AskedPiece asked, CountingLines counting, DressingDoc dressing)
    {
        var later = counting.Lines.Where(line => (line.Masks ?? []).Any(mask => mask.Of is { } of && PlacedLater(dressing, of, asked.Kind))).Select(line => line.Id).ToArray();
        Finding[] blind = later.Length == 0 ? []
            : [Finding.NotAsked($"{string.Join(", ", later)} keeps off a piece placed later, which only the finished map is judged by", later)];
        string[] still = asked.Kind switch
        {
            PieceKinds.House => [.. new[] { DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround }.Select(RuleNames.NameOf)],
            PieceKinds.Tree => [.. new[] { LossCriteria.TreeKeepsItsTrunk, LossCriteria.TrunkOverGround, LossCriteria.TreeKeepsItsCrown, LossCriteria.TreeKeepsItsFoot }.Select(criterion => criterion.Name)],
            PieceKinds.Boulder or PieceKinds.Object => [LossCriteria.PieceKeepsItsBlocks.Name],
            _ => [],
        };
        still = [.. still, .. counting.Lines.Where(line => line.Parts is not null && !still.Contains(line.Id)).Select(line => line.Id)];
        return still.Length == 0 ? blind
            : [.. blind, Finding.NotAsked($"the build may still decline a column marked {May} under {string.Join(", ", still)}, and a piece placed there can push out one placed later", still)];
    }

    private static bool PlacedLater(DressingDoc dressing, string word, string kind)
    {
        var other = PieceKinds.All.Contains(word) ? [word]
            : dressing.Pieces.Where(placement => placement.Id == word || PlacedPieces.RecipeOf(placement) == word).Select(PlacedPiece.PieceOf).ToList();
        return ReaderTable.PlaceOfPiece(kind) is { } place && other.Any(each => ReaderTable.PlaceOfPiece(each) is { } after && after > place);
    }

    private static IReadOnlyDictionary<string, Columns> RegionsFor(BuiltWorld built, WorldProvenance record, AskedPiece asked)
    {
        var regions = built.Regions ?? DressingScope.Regions(built.Standing, built.Shells);
        if (asked.Placed is not RecipedPiece { Blocks: not null, Room: { } room }) return regions;
        var rooms = built.Provenance.Pieces.Where(piece => piece.Id.Unit == asked.Id).Select(piece => piece.Parent).OfType<PieceId>().ToHashSet();
        return rooms.Count == 0 ? regions : Questions.BesideItsRooms(record, built.Standing, regions, rooms);
    }

    private static string? KindOfRecipe(PieceRecipe recipe, DressingDoc doc, string key) => recipe switch
    {
        TreeStyle => PieceKinds.Tree,
        BoulderStyle => PieceKinds.Boulder,
        HouseStyleRef => PieceKinds.House,
        BlocksRecipe when (doc.Pieces.OfType<RecipedPiece>().FirstOrDefault(piece => piece.Blocks is not null && piece.RecipeKey == key)?.StatedKind ?? PieceKinds.Object)
            is var stated && KeptColumns.Kinds.Contains(StatedRecipes.KindOf(stated)) => stated,
        _ => null,
    };

    private static PlacedPiece PieceOf(PieceRecipe recipe, string kind) => recipe switch
    {
        TreeStyle tree => new TreePiece { Style = tree },
        BoulderStyle boulder => new BoulderPiece { Style = boulder },
        HouseStyleRef house => new HousePiece { Style = house.Shell },
        BlocksRecipe blocks => RecipedPiece.Of(kind, blocks),
        _ => throw new ArgumentException("no piece is built from this recipe", nameof(recipe)),
    };

    private sealed record Form(IReadOnlyList<Column> Foot, int Top, int Over, IReadOnlyDictionary<Column, CourseSet> Blocks);

    private sealed class Asking(BuiltWorld built, Space space, Fold fold, AskedPiece asked, CountingLines counting, IReadOnlyList<PlacementRuleJson>? lines, StackedWater? stacked)
    {
        private AskedMasks? masks;
        private readonly Dictionary<int, Func<Column, int?, Criterion?>> stops = [];
        private readonly Dictionary<object, Form> forms = [];
        private Dictionary<Column, CourseSet>? trees;
        private int? houseRise;

        private IReadOnlyDictionary<Column, int> Ground => space.Surface!;

        private bool Raised => asked.Placed is IStatedHeight { Height.Raised: true };

        public string? Refuses(Column column)
        {
            if (asked.Kind == PieceKinds.House) return RefusesHouse(column);
            var form = FormFor(column);
            var aloft = asked.Placed is IPointPlacement { Course: not null };
            var copies = Frames(column).Select(frame => Copy(form, frame, aloft)).ToList();
            var chestAt = asked.Placed is ChestPiece { Course: { } course } ? course : (int?)null;
            if (chestAt is { } under && copies.Any(copy => Refusing(ChestCriteria.ChestOnABlock, copy.Blocks.Keys.Count(cell => space.Record.BlockAt(cell.X, under - 1, cell.Z) is null))))
                return ChestCriteria.ChestOnABlock.Name;
            for (var at = 0; at < copies.Count; at++)
            {
                var (foot, from, top, blocks) = copies[at];
                if (!aloft && Refusing(PlacedCriteria.PieceOverGround, foot.Count(cell => !Ground.ContainsKey(cell)))) return PlacedCriteria.PieceOverGround.Name;
                var held = foot.Except(copies.Skip(at + 1).SelectMany(later => later.Foot));
                var standing = StopsFor(Math.Max(1, top - from + 1));
                if (KeptColumns.First(standing, held, from) is { } stopped && !(stopped.Name == PlacedCriteria.PieceOverGround.Name
                        && (aloft || !Refusing(PlacedCriteria.PieceOverGround, held.Count(cell => standing(cell, from)?.Name == stopped.Name)))))
                    return stopped.Name;
                if (Masked(foot, from, top) is { } line)
                    return line;
                if (asked.Kind == PieceKinds.Tree && asked.Placed is not null && Held(TreeCriteria.TreesApart) is { Verdict: Severity.Decline } && Touches(blocks, copies.Where((_, other) => other != at).Select(other => other.Blocks)))
                    return TreeCriteria.TreesApart.Name;
            }
            if (chestAt is { } taken && copies.Any(copy => copy.Blocks.Keys.Any(cell => space.Record.BlockAt(cell.X, taken, cell.Z) is not null)))
                return LossCriteria.ChestInAFreePlace.Name;
            return asked.Kind == PieceKinds.Tree && Held(TreeCriteria.TreeOnSoil) is { } soil && copies.Any(copy => !OnSoil(copy.Foot, soil.Limits[0].Low ?? 0))
                ? TreeCriteria.TreeOnSoil.Name : null;
        }

        private Criterion? Held(Criterion rule) => Judge.ForKind(rule, space.Rules, asked.Kind);

        private bool Refusing(Criterion rule, int broken) => Held(rule) is { } held && (ReferenceEquals(held, rule) || held.Verdict == Severity.Decline)
            && (held.Limits is [var limit] ? limit.Outside(broken) > 0 : broken > 0);

        private (Column[] Foot, int From, int Top, Dictionary<Column, CourseSet> Blocks) Copy(Form form, Frame frame, bool aloft)
        {
            var foot = form.Foot.Select(cell => (Column)frame.ToMap(cell)).ToArray();
            var lowest = foot.Where(Ground.ContainsKey).Select(cell => Ground[cell]).DefaultIfEmpty(Placer.NoGround).Min();
            var course = asked.Placed is IPointPlacement { Course: { } stated } && asked.Kind is PieceKinds.Object or PieceKinds.Chest
                ? stated : Lowest(foot) + form.Over;
            var top = course + form.Top;
            var blocks = form.Blocks.ToDictionary(block => (Column)frame.ToMap(block.Key), block => block.Value.Shifted(course - Canonical));
            return (foot, Raised && blocks.Count > 0 ? blocks.Values.Min(courses => courses.Lowest) : aloft ? Math.Min(course, top) : Math.Min(lowest, top), top, blocks);
        }

        private string? Masked(IEnumerable<Column> foot, int from, int to)
        {
            masks ??= new AskedMasks(asked.Placed is IPointPlacement { Course: not null } ? counting.Aloft : counting.Masked, Ground, new MaskSurroundings(built.World, fold.Canonical, null, space.Record,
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
            var style = (asked.Placed as HousePiece)?.Style ?? new HouseStyle();
            var plans = Frames(column, plan).ToList();
            var walls = plans.Select(at => at.Cells.Select(cell => (Column)cell).ToList()).ToList();
            var lowest = walls.SelectMany(cells => cells).Where(Ground.ContainsKey).Select(cell => Ground[cell]).DefaultIfEmpty(Placer.NoGround).Min();
            var rise = houseRise ??= asked.Placed is null ? asked.Rise : RiseOf(style, plan.Bounds.Width, plan.Bounds.Depth);
            foreach (var cells in walls)
            {
                if (Refusing(PlacedCriteria.PieceOverGround, cells.Count(cell => !Ground.ContainsKey(cell)))) return PlacedCriteria.PieceOverGround.Name;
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
            ? known : buried[rise] = HouseSite.Fails(SlopeCriteria.HouseNotBuried, plan, style, asked.Word, Ground, space.Rules) is { Severity: Severity.Decline };

        private readonly Dictionary<(int, int), Func<Column, int?, Criterion?>> houseStops = [];

        private Func<Column, int?, Criterion?> StopsFor(int height, IReadOnlyList<Criterion> among)
        {
            var key = (height, among.Any(row => row.Name == PlacedCriteria.PieceOffChest.Name) ? 1 : 0);
            if (!houseStops.TryGetValue(key, out var found)) houseStops[key] = found = KeptColumns.Stops(space, asked.Kind, height, among);
            return found;
        }

        private Func<Column, int?, Criterion?> StopsFor(int height)
        {
            if (!stops.TryGetValue(height, out var found)) stops[height] = found = KeptColumns.Stops(space, asked.Kind, height, counting.Rows, Raised);
            return found;
        }

        private IEnumerable<Frame> Frames(Column column)
        {
            var turn = asked.Placed is IPointPlacement point && asked.Id is not null ? Turns.Quarters(point.Turn / 90) : default;
            var frame = new Frame(column, turn);
            return PlacedPieces.Copies(asked.Placed, frame, fold);
        }

        private IEnumerable<BuildingPlan> Frames(Column column, BuildingPlan plan)
        {
            var middle = new Frame(plan.Bounds.Centre);
            var copies = asked.Placed is null or HousePiece { Blocks: null } ? PlacedPieces.Copies(null, middle, fold) : [middle];
            return copies.Select(image => plan.CarriedBy(middle.Inverse().Then(image)));
        }

        private BuildingPlan? PlanAt(Column column)
        {
            if (asked.Placed is HousePiece { Blocks: null } house && house.Plan() is { } authored)
                return authored.CarriedBy(new Frame(new Column(authored.Bounds.MinX, authored.Bounds.MinZ).OffsetTo(column)));
            return new BuildingPlan(ColumnRect.FromSize(column.X, column.Z, asked.Width, asked.Depth));
        }

        private int Lowest(IReadOnlyList<Column> foot)
        {
            var wade = asked.Placed is not null && PlacedPieces.WritesOf(asked.Placed, lines) == Writes.Wade;
            var courses = foot.Where(Ground.ContainsKey).Select(cell => wade ? StandingWater.BedUnder(built.World, cell.X, Ground[cell], cell.Z) : Ground[cell]).ToList();
            return courses.Count == 0 ? Placer.NoGround : courses.Min();
        }

        private Form FormFor(Column column)
        {
            if (asked.Placed is null)
            {
                var rect = ColumnRect.FromSize(0, 0, asked.Width, asked.Depth).Cells().Select(cell => (Column)cell).ToList();
                return new Form(rect, asked.Rise - 1, 0, new Dictionary<Column, CourseSet>());
            }
            object key = asked.Placed is BoulderPiece { Blocks: null } ? SurfaceGradient.Rise(Ground, column.X, column.Z) : asked.Placed;
            if (forms.TryGetValue(key, out var known)) return known;
            return forms[key] = Built(column);
        }

        private Form Built(Column column)
        {
            var placement = asked.Placed!;
            var stamp = placement switch
            {
                RecipedPiece { Blocks: { } recipe } => StatedRecipe.Build(recipe),
                TreePiece tree => TreeRecipe.Build(new(tree.Style, tree.Seed)),
                BoulderPiece boulder => BoulderRecipe.Build(new(boulder.Style, boulder.Seed, SurfaceGradient.Rise(Ground, column.X, column.Z))),
                ChestPiece chest => ChestRecipe.Build(new ChestSettings(chest.Items, Lid: false, OnGround: chest.Course is null)),
                _ => throw new InvalidOperationException($"{asked.Kind} is not built at one point"),
            };
            var piece = new Piece(new PieceId(asked.Kind, "asked", 0), new Placement(default, new Height.Absolute(Canonical), Writes.Yield), Settings: placement);
            var seat = new PieceSite(placement, new ReadyPiece(stamp, piece));
            var blocks = seat.Wanted.Where(at => at.Block.Id != Blocks.Air).GroupBy(at => new Column(at.Block.X, at.Block.Z))
                .ToDictionary(at => at.Key, at => at.Aggregate(default(CourseSet), (all, block) => all.With(block.Block.Y)));
            var top = seat.Wanted.Count == 0 ? 0 : seat.Wanted.Max(at => at.Block.Y) - Canonical;
            return new Form(Questions.FootOf(seat), top, placement is RecipedPiece { Blocks: not null, Height: Height.Area area } ? area.Difference : 0, blocks);
        }

        private bool OnSoil(IReadOnlyList<Column> foot, double least)
        {
            var soil = BlockGroups.Named(BlockGroups.RootingSoil)!;
            var courses = foot.Where(cell => Ground.GetValueOrDefault(cell) > 0).Distinct()
                .ToDictionary(cell => cell, cell => CourseSet.Span(Ground[cell], Ground[cell]));
            var ring = GroupShare.InsideTheRim(GroupShare.Beside(built.World, built.Provenance, courses, bare: true), Rooting, Ground);
            return ring.Count > 0 && ring.Count(Rooting) >= least * ring.Count;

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
