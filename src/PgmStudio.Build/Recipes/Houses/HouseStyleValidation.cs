using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Intent;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>
/// The gate a <see cref="HouseStyle"/> is checked against before it is stored — beside the style rather than in
/// a driver. A style that cannot be built as stated is refused when it is posted; one that builds against the
/// author's verdicts on how a house looks (<c>HS7</c>–<c>HS19</c>) is stored with complaints naming them.
///
/// <para><see cref="Check"/> is safe to run on any house, decorative or objective, whatever it is built for:
/// every fault it names is a property of the style's own geometry or materials, never of what the building is
/// <em>for</em>. No style the library is seeded with trips it. A stair-lattice or a slab-banded window is
/// allowed on any house, spawns included, so long as its block is the kind the form needs
/// (<see cref="HouseStyleRules.BlockKind"/>); neither form is a defect to be refused on its own.</para>
/// </summary>
public static class HouseStyleValidation
{
    /// <summary>Every fault in <paramref name="style"/> its own geometry can name: a block used for a
    /// geometric role that is not the kind that role needs, a doorway that does not clear the least height a
    /// door may, and a roof whose own materials are wrong for its pitch or its family.</summary>
    public static Findings Check(HouseStyle style)
    {
        var findings = new List<Finding>();
        findings.AddRange(FieldCheck.Of(HouseStyleFields.Shell, style));
        findings.AddRange(CheckWindow("windows", style.Windows));
        findings.AddRange(CheckWindow("roof.gableWindows", style.Roof.GableWindows));
        for (var at = 0; at < style.Storeys.Count; at++)
            if (style.Storeys[at].Windows is { } storeyWindows)
                findings.AddRange(CheckWindow($"storeys[{at}].windows", storeyWindows));
        findings.AddRange(CheckRoof(style.Roof));
        CheckPartMaterials(style, findings);
        CheckDoorHasWall(style, findings);
        CheckFooting(style.Foundation, findings);
        if (style.Porch is { } porch)
        {
            findings.AddRange(CheckRoofForm(porch.Roof, "porch.roof"));
            if (porch.Canopy is { } canopy) findings.AddRange(FieldCheck.Of(HouseStyleFields.Plane, new("porch.canopy", canopy)));
        }
        findings.AddRange(DoorHeight(style.Doorway));
        findings.AddRange(PorchHeight(style));
        CheckBeamsHaveTimber(style, findings);
        CheckFrameTimber(style, findings);
        CheckBeamsHavePosts(style, findings);
        CheckGableAgainstVerge(style, findings);
        CheckLogAtTheFoot(style, findings);
        CheckStiltFloor(style, findings);
        CheckCheckerAgainstPosts(style, findings);
        CheckFloorChecker(style, findings);
        findings.AddRange(StylePaintFields.Check(style));
        return findings;
    }

    private static Findings DoorHeight(Doorway doorway) => StatedCheck.Of(
        [new StatedRect(LayoutRoles.DoorOpening, ColumnRect.FromSize(0, 0, 1, 1), Top: (double)doorway.Clearance)], field: "doorway.height");

    private static Findings PorchHeight(HouseStyle style)
    {
        if (style.Porch is not { Depth: > 0 } porch) return Findings.None;
        var plan = ColumnRect.FromSize(0, 0, porch.Depth, porch.Depth);
        return StatedCheck.Of(
        [
            new StatedRect(LayoutRoles.HouseWall, plan, Top: style.WallCourses),
            new StatedRect(LayoutRoles.PorchRoof, plan, Top: style.Doorway.Height + PorchClearance + style.PorchCanopyRise()),
        ], field: "porch");
    }

    /// <summary>The air between a doorway's top course and the canopy over it, in courses — what the stamper
    /// seats a canopy by, and therefore what a wall has to reach for the canopy to stand under its eave.</summary>
    private const int PorchClearance = 2;

    /// <summary>A count of courses as a message states it: "1 course", "3 courses".</summary>
    // ── a block named for a geometric role, never checked to be that kind of block ────────────────────────

    // ── a beam is a log, and a part built of two blocks is built of one material ──────────────────────────

    /// <summary>HS9 — beam ends coming out of a course that is not a laid log. The ends are laid at each seam,
    /// in the top course of the storey under it, so that course is the floor timber they are the ends of; a laid
    /// log on any other course carries nothing they belong to. A building of one storey has no seam and lays no
    /// ends, so the word on it is inert rather than wrong.</summary>
    private static void CheckBeamsHaveTimber(HouseStyle style, List<Finding> findings)
    {
        if (!style.Beams.Any) return;
        var levels = style.ResolvedStoreys;
        for (var at = 0; at < levels.Count - 1; at++)
        {
            var wall = levels[at].Wall ?? style.Wall;
            var seam = levels[at].Courses(topmost: false) - 1;
            var course = levels[at].Head ?? wall.At(seam).Material;
            if (course is LaidLogMaterial) continue;

            var field = at < style.Storeys.Count && style.Storeys[at].Head is not null ? $"storeys[{at}].head"
                : style.Head is not null ? "head"
                : $"storeys[{at}].wall";
            findings.Add(new Finding(HouseStyleRules.BeamsWithoutTimber,
                $"storey {at} of the house has beam ends of {Blocks.CutFrom(style.Beams.Block, style.Beams.Data)} "
                + $"on a top course that is {Describe(course)}, not a laid log",
                Severity.Complaint, Field: field));
        }
    }

    /// <summary>HS11 — beam ends at a seam whose storey stands on corners that are not log.</summary>
    private static void CheckBeamsHavePosts(HouseStyle style, List<Finding> findings)
    {
        if (!style.Beams.Any) return;
        var levels = style.ResolvedStoreys;
        for (var at = 0; at < levels.Count - 1; at++)
        {
            if (levels[at].Post is SolidMaterial post && Blocks.Is(post.Id, BlockTag.Log)) continue;

            findings.Add(new Finding(HouseStyleRules.BeamsWithoutPosts,
                $"storey {at} of the house has beam ends of {Blocks.CutFrom(style.Beams.Block, style.Beams.Data)} "
                + $"on corners that are {Describe(levels[at].Post)}, not log posts",
                Severity.Complaint, Field: $"storeys[{at}].post"));
        }
    }

    /// <summary>Every wall a style states: the building's own and each storey's, since a storey with no wall
    /// of its own falls back to the building's.</summary>
    private static IEnumerable<RoomPart> WallParts(HouseStyle style)
    {
        yield return style.Wall;
        foreach (var storey in style.Storeys)
            if (storey.Wall is { } wall) yield return wall;
    }

    /// <summary>A material as a finding names it: its block where it lays one, else its kind.</summary>
    private static string Describe(TerrainMaterial? material) => material switch
    {
        null => "the wall itself",
        _ when SingleBlock(material) is { } block => Blocks.CutFrom(block.Id, block.Data),
        _ => $"a {material.GetType().Name.Replace("Material", "").ToLowerInvariant()} pattern",
    };

    /// <summary>The timbers of one frame: the corner post, the beam ends that dock against it and the laid-log
    /// course they are the ends of. A frame in two woods is a frame nobody cut.</summary>
    private static void CheckFrameTimber(HouseStyle style, List<Finding> findings)
    {
        if (!style.Beams.Any || style.ResolvedStoreys.Count < 2) return;
        var beam = Blocks.CutFrom(style.Beams.Block, style.Beams.Data);

        foreach (var (where, id, data) in Timbers(style))
            if (Blocks.CutFrom(id, data) != beam)
                findings.Add(new Finding(HouseStyleRules.PartMaterial,
                    $"the beams of the house are {beam} and {where} is {Blocks.CutFrom(id, data)}, "
                    + "a different material", Severity.Complaint,
                    Field: where));
    }

    /// <summary>HS12 — a gable face in the verge's block. The face is the style's own gable where it names one
    /// and the top storey's last wall course carried up where it does not, which is what the stamp lays.</summary>
    private static void CheckGableAgainstVerge(HouseStyle style, List<Finding> findings)
    {
        if (style.Roof.Form is RoofForm.Hip or RoofForm.Flat) return;
        if (style.Roof.Verge.IsAir() || SingleBlock(style.Roof.Verge) is not { } verge) return;
        var topWall = style.ResolvedStoreys[^1].Wall ?? style.Wall;
        var named = style.Roof.Gable is not null;
        if (SingleBlock(style.Roof.Gable ?? topWall.At(topWall.Extent - 1).Material) is not { } gable) return;
        if (gable != verge) return;

        findings.Add(new Finding(HouseStyleRules.GableAsVerge,
            $"the gable of the house is {Blocks.CutFrom(gable.Id, gable.Data)}, the same block as its verge",
            Severity.Complaint, Field: named ? "roof.gable" : "roof.verge"));
    }

    /// <summary>HS13 — the ground storey's first course laid in log.</summary>
    private static void CheckLogAtTheFoot(HouseStyle style, List<Finding> findings)
    {
        var ground = style.ResolvedStoreys[0].Wall ?? style.Wall;
        if (ground.At(0).Material is not LaidLogMaterial laid) return;

        findings.Add(new Finding(HouseStyleRules.LogAtTheFoot,
            $"the ground storey of the house has a laid log of {Blocks.CutFrom(laid.Id, laid.Data)} "
            + "as its first course",
            Severity.Complaint, Field: style.Storeys.Count > 0 ? "storeys[0].wall" : "wall"));
    }

    /// <summary>The one block a material lays wherever it is put, or null for a pattern of several. A laid log
    /// is its log: the axis it turns to is the stamp's, not a different block.</summary>
    private static (int Id, int Data)? SingleBlock(TerrainMaterial material) => material switch
    {
        SolidMaterial solid => (solid.Id, solid.Data),
        LaidLogMaterial laid => (laid.Id, laid.Data),
        _ => null,
    };

    /// <summary>The blocks a frame is made of besides the beams: every post the style names, and every
    /// laid-log course a wall or a head carries. Only logs are asked — a post of stone is a pier, not a timber, and the
    /// question of what a frame is cut from does not arise.</summary>
    private static IEnumerable<(string Where, int Id, int Data)> Timbers(HouseStyle style)
    {
        if (style.Post is SolidMaterial post && Blocks.Is(post.Id, BlockTag.Log))
            yield return ("post", post.Id, post.Data);
        for (var at = 0; at < style.Storeys.Count; at++)
            if (style.Storeys[at].Post is SolidMaterial storeyPost && Blocks.Is(storeyPost.Id, BlockTag.Log))
                yield return ($"storeys[{at}].post", storeyPost.Id, storeyPost.Data);
        foreach (var part in WallParts(style))
            foreach (var band in part.Stack.Bands)
                if (band.Material is LaidLogMaterial laid) yield return ("the wall's laid log", laid.Id, laid.Data);
        if (style.Head is LaidLogMaterial head) yield return ("head", head.Id, head.Data);
        for (var at = 0; at < style.Storeys.Count; at++)
            if (style.Storeys[at].Head is LaidLogMaterial storeyHead)
                yield return ($"storeys[{at}].head", storeyHead.Id, storeyHead.Data);
    }

    /// <summary>Every pair of blocks that has to read as one line: a door head's stair and the slab that fills
    /// it, a window's block and the block it is seated in. Each pair is checked only where both halves are
    /// actually named — a window with no host names none.</summary>
    private static void CheckPartMaterials(HouseStyle style, List<Finding> findings)
    {
        var head = style.Doorway.Head;
        if (head.Form != DoorHeadForm.None && head.Fill == DoorHeadFill.UpperSlab
            && !Blocks.SameMaterial(head.Block, 0, head.FillBlock, head.FillData))
            findings.Add(new Finding(HouseStyleRules.PartMaterial,
                $"the `doorway.head.block` of the house is {Blocks.CutFrom(head.Block, 0)} and its fill is "
                + $"{Blocks.CutFrom(head.FillBlock, head.FillData)}, a different material", Severity.Complaint,
                Field: "doorway.head.fillBlock"));

        void Window(string where, WindowStyle? window)
        {
            if (window is not { } win || win.Form == WindowForm.None || win.HostBlock < 0) return;
            if (!Blocks.SameMaterial(win.Block, win.Data, win.HostBlock, win.HostData))
                findings.Add(new Finding(HouseStyleRules.PartMaterial,
                    $"the `{where}.block` of the house is {Blocks.CutFrom(win.Block, win.Data)} and its host "
                    + $"block is {Blocks.CutFrom(win.HostBlock, win.HostData)}, a different material", Severity.Complaint,
                    Field: $"{where}.hostBlock"));
        }
        Window("windows", style.Windows);
        Window("gableWindows", style.Roof.GableWindows);
        for (var at = 0; at < style.Storeys.Count; at++)
            Window($"storeys[{at}].windows", style.Storeys[at].Windows);
    }

    /// <summary>A door <b>head</b> written over a storey whose wall is air across the doorway's own courses.
    /// The head is what the rule is about and not the doorway: an opening cut in an open storey is nothing at
    /// all, while an arch and its lintel stand in mid-air over the stilts. Asked of the ground storey, which
    /// is the one a door is cut through, and only where the house states storeys of its own — a house whose
    /// wall is the fallback has a wall.</summary>
    private static void CheckDoorHasWall(HouseStyle style, List<Finding> findings)
    {
        if (style.Doorway.Head.Form == DoorHeadForm.None) return;
        if (!IsOnStilts(style)) return;

        findings.Add(new Finding(HouseStyleRules.DoorWithoutWall,
            $"the ground storey of the house has no wall across the {Wording.Count(Math.Max(1, style.Doorway.Height), "course")} "
            + "of its doorway, which has a door head", Severity.Complaint,
            Field: "doorway.head.form"));
    }

    /// <summary>HS10 — a stilt storey standing on a floor. Reads a stilt storey the way <see cref="HouseStyleRules.DoorWithoutWall"/> does,
    /// so the two cannot disagree about what one is: a ground storey whose wall is air for the whole of the
    /// doorway's courses. Where that storey stands on a plate of anything but air, the ground the stilts were
    /// raised over is covered by it.</summary>
    private static void CheckStiltFloor(HouseStyle style, List<Finding> findings)
    {
        if (!IsOnStilts(style)) return;
        if (style.Foundation.Plate.Stack.Bands.All(band => band.Material.IsAir())) return;

        findings.Add(new Finding(HouseStyleRules.StiltFloor,
            $"the ground storey of the house is open across the {Wording.Count(Math.Max(1, style.Doorway.Height), "course")} "
            + "of its doorway and stands on a plate that is not air",
            Severity.Complaint, Field: "foundation.plate"));
    }

    /// <summary>Whether the ground storey is open for the whole of the doorway's courses — a house on stilts,
    /// an open undercroft. One reading, so <see cref="HouseStyleRules.DoorWithoutWall"/> and
    /// <see cref="HouseStyleRules.StiltFloor"/> mean the same thing by it.</summary>
    private static bool IsOnStilts(HouseStyle style)
    {
        if (style.Storeys.Count == 0 || style.Storeys[0].Wall is not { } wall) return false;
        for (var course = 0; course < Math.Max(1, style.Doorway.Height); course++)
            if (!wall.At(course).Material.IsAir()) return false;
        return true;
    }

    /// <summary>HS7 — a footing, of any block round a plate of any depth.</summary>
    private static void CheckFooting(Foundation foundation, List<Finding> findings)
    {
        if (foundation.Footing is not { } footing) return;
        findings.Add(new Finding(HouseStyleRules.Footing,
            $"the foundation of the house has a footing of {Describe(footing)}",
            Severity.Complaint, Field: "foundation.footing"));
    }

    /// <summary>What is wrong with the roof form stated at a path.</summary>
    public static Findings CheckRoofForm(RoofForm form, string field) =>
        FieldCheck.Of(HouseStyleFields.Form, new PartAt<RoofForm>(field, form));

    /// <summary>HS15 — a storey's wall checkered in the log its own corner posts are cut from. Asked storey by
    /// storey, since the post that stands beside a checker is that storey's.</summary>
    private static void CheckCheckerAgainstPosts(HouseStyle style, List<Finding> findings)
    {
        var levels = style.ResolvedStoreys;
        for (var at = 0; at < levels.Count; at++)
        {
            if (levels[at].Post is not SolidMaterial post || !Blocks.Is(post.Id, BlockTag.Log)) continue;
            var wall = levels[at].Wall ?? style.Wall;
            if (!wall.Stack.Bands.Any(band => CheckersIn(band.Material, post))) continue;

            findings.Add(new Finding(HouseStyleRules.CheckerInPostWood,
                $"storey {at} of the house has a wall checkered in {Blocks.CutFrom(post.Id, post.Data)} log, "
                + "the same log as its corner posts",
                Severity.Complaint, Field: style.Storeys.Count > 0 ? $"storeys[{at}].wall" : "wall"));
        }
    }

    /// <summary>Whether a material checkers the wall in <paramref name="post"/>'s own log: a log checker cut from
    /// it, or a checker one of whose squares is that log, standing or laid — looked for through the patterns a
    /// checker can sit inside.</summary>
    private static bool CheckersIn(TerrainMaterial material, SolidMaterial post)
    {
        bool IsPostLog(TerrainMaterial square) => SingleBlock(square) is { } block
            && block.Id == post.Id && Blocks.KindOf(block.Id, block.Data) == Blocks.KindOf(post.Id, post.Data);

        return material switch
        {
            LogCheckerMaterial logs => IsPostLog(new SolidMaterial(logs.Id, logs.Data)),
            CheckerMaterial checker => IsPostLog(checker.Even) || IsPostLog(checker.Odd),
            BandedMaterial banded => (banded.Stack?.Bands ?? []).Any(band => CheckersIn(band.Material, post)),
            WallRunMaterial run => (run.Runs ?? []).Any(stripe => CheckersIn(stripe.Material, post)),
            WallDiagonalMaterial diagonal => (diagonal.Runs ?? []).Any(stripe => CheckersIn(stripe.Material, post)),
            WallFrameMaterial frame => CheckersIn(frame.Edge, post) || CheckersIn(frame.Fill, post),
            _ => false,
        };
    }

    /// <summary>HS24 — a floor checkered in a dirt block and cobblestone: grass, dirt of any kind, farmland,
    /// mycelium or a grass path against cobblestone or mossy cobblestone, looked for through a banded stack.</summary>
    private static void CheckFloorChecker(HouseStyle style, List<Finding> findings)
    {
        static bool Dirt(TerrainMaterial square) => SingleBlock(square) is { } block
            && (block.Id == Blocks.Dirt || Blocks.Is(block.Id, BlockTag.Surfacing));
        static bool Cobble(TerrainMaterial square) => SingleBlock(square) is { Id: Blocks.Cobblestone or Blocks.MossyCobblestone };
        static bool DirtAndCobble(TerrainMaterial material) => material switch
        {
            CheckerMaterial checker => (Dirt(checker.Even) && Cobble(checker.Odd)) || (Cobble(checker.Even) && Dirt(checker.Odd)),
            BandedMaterial banded => (banded.Stack?.Bands ?? []).Any(band => DirtAndCobble(band.Material)),
            _ => false,
        };

        foreach (var floor in FloorMaterials(style).Where(entry => DirtAndCobble(entry.Part))
                     .Select(entry => entry.Field).Distinct())
            findings.Add(new Finding(HouseStyleRules.DirtAndCobbleFloor,
                $"the `{floor}` of the house is a checker of a dirt block and cobblestone",
                Severity.Complaint, Field: floor));
    }

    /// <summary>Every material a floor is laid in, with its field.</summary>
    internal static IEnumerable<PartAt<TerrainMaterial>> FloorMaterials(HouseStyle style)
    {
        yield return new("foundation.plate", style.Foundation.Deck);
        foreach (var zone in Zones("foundation.surface", style.Foundation.Surface)) yield return zone;
        for (var at = 0; at < style.Storeys.Count; at++)
        {
            if (style.Storeys[at].Deck is { } deck) yield return new($"storeys[{at}].deck", deck);
            if (style.Storeys[at].Surface is { } surface)
                foreach (var zone in Zones($"storeys[{at}].surface", surface)) yield return zone;
        }

        static IEnumerable<PartAt<TerrainMaterial>> Zones(string at, FloorSurface surface)
        {
            if (surface.Field is { } field) yield return new($"{at}.field", field);
            if (surface.Border is { } border) yield return new($"{at}.border", border);
            if (surface.Inlay is { } inlay) yield return new($"{at}.inlay", inlay);
        }
    }

    /// <summary>Every material a building shows outside, with its field.</summary>
    internal static IEnumerable<PartAt<TerrainMaterial>> Faces(HouseStyle style)
    {
        foreach (var band in style.Wall.Stack.Bands) yield return new("wall", band.Material);
        if (style.Head is { } head) yield return new("head", head);
        for (var at = 0; at < style.Storeys.Count; at++)
        {
            if (style.Storeys[at].Wall is { } wall)
                foreach (var band in wall.Stack.Bands) yield return new($"storeys[{at}].wall", band.Material);
            if (style.Storeys[at].Head is { } storeyHead) yield return new($"storeys[{at}].head", storeyHead);
        }
        if (style.Roof.Gable is { } gable) yield return new("roof.gable", gable);
        yield return new("roof.body", style.Roof.Body);
        yield return new("roof.verge", style.Roof.Verge);
        if (style.Porch?.Canopy is { } canopy) yield return new("porch.canopy", canopy);
    }

    /// <summary>Every material a style names, floors aside, with its field.</summary>
    internal static IEnumerable<PartAt<TerrainMaterial>> NamedMaterials(HouseStyle style)
    {
        foreach (var face in Faces(style)) yield return face;
        foreach (var band in style.Foundation.Plate.Stack.Bands) yield return new("foundation.plate", band.Material);
        if (style.Foundation.Footing is { } footing) yield return new("foundation.footing", footing);
        if (style.Post is { } post) yield return new("post", post);
        for (var at = 0; at < style.Storeys.Count; at++)
        {
            if (style.Storeys[at].Post is { } storeyPost) yield return new($"storeys[{at}].post", storeyPost);
            if (style.Storeys[at].Deck is { } deck) yield return new($"storeys[{at}].deck", deck);
        }
        if (style.Beams.Block >= 0) yield return new("beams.block", new SolidMaterial(style.Beams.Block, style.Beams.Data));
    }

    /// <summary>What is wrong with the block of a window stated at a path.</summary>
    public static Findings CheckWindow(string field, WindowStyle windows) =>
        FieldCheck.Of(HouseStyleFields.Window, new PartAt<WindowStyle>(field, windows));

    // ── a roof's own materials ─────────────────────────────────────────────────────────────────────────────

    /// <summary>Every fault a roof's own materials can name: a slab block that is not a slab, a slab named as
    /// a whole-block roof, and a log or a ground material standing in for the roof or the verge.
    ///
    /// <para>Asked of the <see cref="RoofStyle"/> rather than of a whole house, because a roof <em>part</em>
    /// in the library is one of these and nothing else — it carries its own form, its pitch and its own
    /// half-course slab, which is what lets the slab/pitch pairing run there as well as on a house. The whole
    /// gate rather than half of it, since a roof saved on its own is stamped exactly as a roof bound onto a
    /// house is.</para></summary>
    public static Findings CheckRoof(RoofStyle roof)
    {
        var findings = new List<Finding>(CheckRoofForm(roof.Form, "roof.form"));
        findings.AddRange(FieldCheck.Of(HouseStyleFields.Roof, roof));
        findings.AddRange(FieldCheck.Of(HouseStyleFields.Plane, new("roof.body", roof.Body)));
        findings.AddRange(FieldCheck.Of(HouseStyleFields.Plane, new("roof.verge", roof.Verge)));

        // A laid log has no slab to continue it in, so a half-course rise over one is a course of logs and a
        // course of something else alternating up the slope.
        if (roof.Slab >= 0 && roof.Body is LaidLogMaterial)
            findings.Add(new Finding(HouseStyleRules.RoofCut,
                "the `roof.body` is laid in logs and the `roof.slab` is set", Severity.Complaint,
                Field: "roof.slab"));

        // The half-course slab is the body continuing by halves, so it is the body's own material. A slab of
        // something else makes the roof two materials in alternating courses, which reads as neither.
        if (roof.Slab >= 0 && roof.Body is SolidMaterial body
            && !Blocks.SameMaterial(body.Id, body.Data, roof.Slab, roof.SlabData))
            findings.Add(new Finding(HouseStyleRules.RoofCut,
                $"the `roof.slab` is {Blocks.CutFrom(roof.Slab, roof.SlabData)} and the `roof.body` is " +
                $"{Blocks.CutFrom(body.Id, body.Data)}, a different material", Severity.Complaint,
                Field: "roof.slab"));

        // The stair is the body climbing in steps, so it is the body's own material, it is never cut from a
        // log, and a roof climbs in halves or in stairs and not both.
        if (roof.Stair >= 0)
        {
            if (roof.Slab >= 0)
                findings.Add(new Finding(HouseStyleRules.RoofSlabAndStair,
                    "the roof has both the `roof.stair` and the `roof.slab` set", Field: "roof.stair"));
            if (roof.Body is LaidLogMaterial)
                findings.Add(new Finding(HouseStyleRules.RoofCut,
                    "the `roof.body` is laid in logs and the `roof.stair` is set", Severity.Complaint, Field: "roof.stair"));
            if (roof.Body is SolidMaterial solid && !Blocks.SameMaterial(solid.Id, solid.Data, roof.Stair, 0))
                findings.Add(new Finding(HouseStyleRules.RoofCut,
                    $"the `roof.stair` is {Blocks.CutFrom(roof.Stair, 0)} and the `roof.body` is " +
                    $"{Blocks.CutFrom(solid.Id, solid.Data)}, a different material", Severity.Complaint, Field: "roof.stair"));
        }
        return findings;
    }

    /// <summary>The block id a material resolves to when it is a bare <see cref="SolidMaterial"/>, or null
    /// for anything patterned.</summary>
    private static int? SolidId(TerrainMaterial material) => material is SolidMaterial solid ? solid.Id : null;

    /// <summary>What a non-solid material is, in the word its own <c>kind</c> uses — so a finding can say
    /// which pattern was found rather than only that one was.</summary>
    private static string Patterned(TerrainMaterial material) =>
        material.GetType().Name.Replace("Material", "").ToLowerInvariant() + " pattern";

    // ── a door's clear height ──────────────────────────────────────────────────────────────────────────────
}
