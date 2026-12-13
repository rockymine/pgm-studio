using PgmStudio.Vocabulary;
using System.Text.Json;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>
/// End-to-end CP/KotH: an intent carrying capture points → world + map.xml. The claim worth proving is the
/// one a hill is won and lost on — that the blocks the world laid are the blocks the XML's regions scope
/// (OB8), and that the volume the XML calls the capture region is a volume a player can actually stand in.
/// A region that misses its pad is a hill PGM will never recolour; a volume that misses the block a standing
/// player occupies is a hill nobody can take, and PGM reports neither.
/// </summary>
public sealed class ControlPointWorldTests
{
    // A plain two-team board. The plan supplies the ground; the points are stated on the intent, which is
    // the surface an agent drives (PUT /api/map/{slug}/intent).
    private const string Json = """
        {
          "plan": 2,
          "meta": { "name": "Hill Probe" },
          "globals": { "cell": 5, "symmetry": "rot_180", "surface": 9, "headroom": 11 },
          "pieces": [
            { "id": "field", "role": "piece", "rect": [-4, -4, 4, 4], "surface": 12 }
          ]
        }
        """;

    private static BuiltWorld Build(params ControlPointIntent[] points)
    {
        var plan = BoardModel.Parse(Json)!;
        var (layout, intent) = BoardCompiler.Compile(plan);
        return WorldBuilder.Build(
            JsonSerializer.Serialize(layout, SketchLayout.Json),
            intent with { ControlPoints = [.. points] });
    }

    private static ControlPointIntent At(double x, double z, string name = "Middle")
        => new() { Name = name, Anchor = new Pt(x, 0, z), Size = 7 };

    // ── the world ───────────────────────────────────────────────────────────────────
    [Test]
    public async Task The_pad_is_laid_in_a_material_PGM_recolours()
    {
        var built = Build(At(0, 0));
        var pad = built.ResolvedIntent.ControlPoints!.Single().PadBox!.Value;

        for (var x = pad.MinX; x < pad.MaxX; x++)
        for (var z = pad.MinZ; z < pad.MaxZ; z++)
            await Assert.That(built.World.GetBlock(x, pad.MinY, z).Id).IsEqualTo(Blocks.StainedClay);
    }

    /// <summary><c>OB29</c> — and the build says so rather than leaving it to the eye. Colour is the map's
    /// only signal that a point was captured, so a pad of blocks PGM does not recolour is a hill that shows
    /// nothing; the board the studio lays passes, which is what the complaint's silence here means.</summary>
    [Test]
    public async Task A_pad_PGM_recolours_raises_nothing()
    {
        await Assert.That(Build(At(0, 0)).Declines
            .Any(finding => finding.Rule == ObjectiveRules.PointNeverChangesColour)).IsFalse();
    }

    /// <summary><c>OB29</c> fires where a display region holds nothing PGM recolours, and it asks the pad and
    /// the sky marker <b>separately</b>: they are two signals, the pie that says who is taking the point and
    /// the flat colour that says who holds it, so a board keeping one and losing the other has lost half of
    /// what a point tells anybody.</summary>
    [Test]
    public async Task A_display_region_PGM_leaves_alone_is_OB29()
    {
        // Hardened clay is the trap the rule is named for: stained clay's plain sibling, outside the set.
        await Assert.That(BlockRoles.IsColorAffected(Blocks.HardenedClay)).IsFalse();
        await Assert.That(BlockRoles.IsColorAffected(Blocks.StainedClay)).IsTrue();

        var built = Build(At(0, 0));
        var point = built.ResolvedIntent.ControlPoints!.Single();
        var pad = point.PadBox!.Value;
        for (var x = pad.MinX; x < pad.MaxX; x++)
        for (var z = pad.MinZ; z < pad.MaxZ; z++)
            built.World.SetBlock(x, pad.MinY, z, Blocks.HardenedClay);

        var finding = WorldBuilder.CapturePointsShowColour(built.World, [point]).Single();
        await Assert.That(finding.Rule).IsEqualTo(ObjectiveRules.PointNeverChangesColour);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("has no block that takes the team colour");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "Middle" });
        // The marker is wool and survives, so only the pie is lost — which is why the two are asked apart.
        await Assert.That(finding.Message).DoesNotContain("sky marker");
    }

    /// <summary>One block is enough, because PGM filters the display region rather than requiring all of it:
    /// a pad a road has partly paved still draws its pie over the clay that is left. Measured on the board a
    /// road actually makes — a stroke's coverage is holes by design, so it never takes a whole pad.</summary>
    [Test]
    public async Task A_pad_a_road_only_partly_paves_still_shows_its_pie()
    {
        var built = Paved(At(0, 0));
        var pad = built.ResolvedIntent.ControlPoints!.Single().PadBox!.Value;

        var laid = new List<int>();
        for (var x = pad.MinX; x < pad.MaxX; x++)
        for (var z = pad.MinZ; z < pad.MaxZ; z++) laid.Add(built.World.GetBlock(x, pad.MinY, z).Id);

        await Assert.That(laid).Contains(Blocks.HardenedClay).Because("the road paves part of the pad");
        await Assert.That(laid).Contains(Blocks.StainedClay).Because("and a worn road leaves the rest");
        await Assert.That(built.Declines.Any(f => f.Rule == ObjectiveRules.PointNeverChangesColour)).IsFalse();
    }

    /// <summary>The board with a road straight across <paramref name="acrossZ"/>, paved in a block PGM leaves
    /// alone — which is what an ordinary road is.</summary>
    private static BuiltWorld Paved(ControlPointIntent point, int acrossZ = 0)
    {
        var plan = BoardModel.Parse(Json)!;
        var (layout, intent) = BoardCompiler.Compile(plan);
        layout.Dressing = JsonSerializer.Deserialize<JsonElement>(Minecraft.Dressing.DressingJson.Serialize(
            new Minecraft.Dressing.DressingDoc
            {
                Props =
                [
                    new Minecraft.Dressing.StrokeProp
                    {
                        Id = "road", Radius = 6, ClaimsGround = true,
                        Points = [[-20, acrossZ], [20, acrossZ]],
                        Pave = new Minecraft.Painting.SolidMaterial(Blocks.HardenedClay),
                    },
                ],
            }));
        return WorldBuilder.Build(JsonSerializer.Serialize(layout, SketchLayout.Json),
                                  intent with { ControlPoints = [point] });
    }

    // What a hill is: ground. If the pad floated the way a destroyable does, nobody could stand on it.
    [Test]
    public async Task The_block_over_the_pad_is_air_a_player_can_stand_in()
    {
        var built = Build(At(0, 0));
        var pad = built.ResolvedIntent.ControlPoints!.Single().PadBox!.Value;
        await Assert.That(built.World.GetBlock(pad.MinX + 3, pad.MinY + 1, pad.MinZ + 3).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task The_pad_is_level_across_its_whole_footprint()
    {
        var built = Build(At(0, 0));
        var pad = built.ResolvedIntent.ControlPoints!.Single().PadBox!.Value;
        await Assert.That(pad.Height).IsEqualTo(1);
    }

    // ── the map.xml the world produced ──────────────────────────────────────────────
    // The capture region has to contain the block a player standing on the pad occupies, or the point can
    // never be captured — PGM tests the block the player's feet are in.
    [Test]
    public async Task The_capture_region_holds_the_block_a_player_on_the_pad_occupies()
    {
        var built = Build(At(0, 0));
        var point = built.ResolvedIntent.ControlPoints!.Single();
        var (pad, capture) = (point.PadBox!.Value, point.CaptureBox!.Value);

        await Assert.That(capture.MinY).IsLessThanOrEqualTo(pad.MinY + 1);
        await Assert.That(capture.LastY).IsGreaterThanOrEqualTo(pad.MinY + 1);
    }

    // The marker is the hill's one changing signal, so it has to be laid in something PGM recolours and in
    // the neutral the pad is built in. White wool: in ColorUtils's set, and white is what 263 of 359 corpus
    // pads are.
    [Test]
    public async Task The_sky_marker_is_white_wool_over_the_build_ceiling()
    {
        var built = Build(At(0, 0));
        var point = built.ResolvedIntent.ControlPoints!.Single();
        var marker = point.MarkerBox!.Value;

        await Assert.That(marker.MinY).IsGreaterThan(built.ResolvedIntent.Build!.MaxHeight!.Value);
        var (block, data) = built.World.GetBlock(marker.MinX + 1, marker.MinY + 1, marker.MinZ + 1);
        await Assert.That(block).IsEqualTo(Blocks.Wool);
        await Assert.That(data).IsEqualTo(BlockColors.BlockDamage(ObjectiveDefaults.ControlPointColor));
    }

    // The marker changes colour only if it is inside the region PGM paints in the owner's dye, and it may
    // not be inside the progress region: that display is a pie about the centre of its own bounds, so a
    // marker in it would sweep about a point in the sky instead of about the pad.
    [Test]
    public async Task The_owner_region_is_the_marker_and_does_not_touch_the_pad()
    {
        var built = Build(At(0, 0));
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.ResolvedIntent);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        var point = map.ControlPoints.Single();
        var resolved = built.ResolvedIntent.ControlPoints!.Single();
        await Assert.That(point.OwnerRegionId).IsNotEmpty();
        await Assert.That(Box(map, point.OwnerRegionId)).IsEqualTo(resolved.MarkerBox!.Value);
        await Assert.That(resolved.MarkerBox!.Value.MinY).IsGreaterThan(resolved.CaptureBox!.Value.LastY);
    }

    // OB8: one box feeds the blocks and the region, so the region cannot miss its own pad.
    [Test]
    public async Task The_emitted_regions_are_the_boxes_the_world_laid()
    {
        var built = Build(At(0, 0));
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.ResolvedIntent);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        var point = map.ControlPoints.Single();
        var resolved = built.ResolvedIntent.ControlPoints!.Single();

        await Assert.That(Box(map, point.CaptureRegionId)).IsEqualTo(resolved.CaptureBox!.Value);
        await Assert.That(Box(map, point.ProgressRegionId)).IsEqualTo(resolved.PadBox!.Value);
    }

    // The whole board an agent asked for, read back off the exported map.
    [Test]
    public async Task A_centre_and_one_side_export_as_a_three_hill_koth_board()
    {
        var plan = BoardModel.Parse(Json)!;
        var (layout, compiled) = BoardCompiler.Compile(plan);
        // As an agent states it: the middle, and one side. The symmetry makes the third.
        var authored = compiled with
        {
            Symmetry = new SymmetryIntent { Mode = "rot_180", CenterX = 0, CenterZ = 0 },
            ControlPoints = [At(0, 0, "Middle"), At(0, 12, "Side")],
        };
        var built = WorldBuilder.Build(JsonSerializer.Serialize(layout, SketchLayout.Json), authored);

        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.ResolvedIntent);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        await Assert.That(map.ControlPoints.Count).IsEqualTo(3);
        await Assert.That(map.Gamemodes).IsEquivalentTo(new[] { "koth" });
        await Assert.That(map.Score!.Limit).IsEqualTo(ObjectiveDefaults.ControlPointScoreLimit);
        // Every one of them, or the board ends on the first capture.
        foreach (var point in map.ControlPoints)
        {
            await Assert.That(point.Required).IsFalse();
            await Assert.That(point.Element).IsEqualTo(ControlPointElement.King);
        }
    }

    private static BlockCuboid Box(Domain.MapXml map, string regionId)
    {
        var region = map.Regions[regionId];
        // A PGM cuboid's max is one past its last block.
        return BlockCuboid.FromLast((int)region.MinX!, (int)region.MinY!, (int)region.MinZ!,
                            (int)region.MaxX! - 1, (int)region.MaxY! - 1, (int)region.MaxZ! - 1);
    }
}
