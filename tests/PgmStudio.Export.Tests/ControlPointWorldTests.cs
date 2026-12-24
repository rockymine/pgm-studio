using PgmStudio.Build.Builder;
using PgmStudio.Vocabulary;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Tests;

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
    // A plain two-team board. The points are stated on the intent, which is the surface an agent drives
    // (PUT /api/map/{slug}/intent).
    private static readonly TestBoard Board = new TestBoard(name: "Hill Probe").Land(-20, -20, 0, 0, 12);

    private static SketchLayout Field() => Board.Layout();

    private static readonly MapIntent Probe = Board.Intent();

    private static BuiltWorld Build(params ControlPointIntent[] points) =>
        WorldBuilder.Build(Field().ToJson(), Probe with { ControlPoints = [.. points] });

    private static ControlPointIntent At(double x, double z, string name = "Middle")
        => new() { Name = name, Anchor = new Pt(x, 0, z), Size = 7 };

    // ── the world ───────────────────────────────────────────────────────────────────
    [Test]
    public async Task The_pad_is_laid_in_a_material_PGM_recolours()
    {
        var built = Build(At(0, 0));
        var pad = built.Standing.PadOf(built.Intent.ControlPoints!.Single())!.Value;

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
        await Assert.That(Blocks.Is(Blocks.HardenedClay, BlockTag.Recoloured)).IsFalse();
        await Assert.That(Blocks.Is(Blocks.StainedClay, BlockTag.Recoloured)).IsTrue();

        var built = Build(At(0, 0));
        var point = built.Intent.ControlPoints!.Single();
        var pad = built.Standing.PadOf(point)!.Value;
        for (var x = pad.MinX; x < pad.MaxX; x++)
        for (var z = pad.MinZ; z < pad.MaxZ; z++)
            built.World.SetBlock(x, pad.MinY, z, Blocks.HardenedClay);

        var finding = StageAnswers.CapturePointsShowColour(built.World, built.Standing).Single();
        await Assert.That(finding.Rule).IsEqualTo(ObjectiveRules.PointNeverChangesColour);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("has no block that takes the team colour");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "Middle" });
        // The marker is wool and survives, so only the pie is lost — which is why the two are asked apart.
        await Assert.That(finding.Message).DoesNotContain("sky marker");
    }

    /// <summary>A road that ends on a pad or crosses it paves up to its edge, and the pad keeps every block.</summary>
    [Test]
    public async Task A_road_leaves_a_pad_whole()
    {
        var built = Paved(At(0, 0));
        var pad = built.Standing.PadOf(built.Intent.ControlPoints!.Single())!.Value;
        var laid = pad.Blocks().Select(at => built.World.GetBlock(at.X, at.Y, at.Z).Id).Distinct();

        await Assert.That(laid).IsEquivalentTo([Blocks.StainedClay]);
        await Assert.That(built.World.GetBlock(pad.MinX - 1, pad.MinY, -1).Id).IsEqualTo(Blocks.HardenedClay);
    }

    /// <summary>A road through every kind of piece on its way repaints the ground between them and nothing else.</summary>
    [Test]
    public async Task A_road_repaints_the_ground_and_no_block_of_a_piece()
    {
        var board = new TestBoard(name: "Road Probe").Land(-40, -40, 40, -5, 8).Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, 8, -25), 0, Side.South)
            .Wool(new Rectangle(-20, -30, -10, -20), new Pt(-15, 8, -25), Side.South);
        SketchLayout Drawn(params PgmStudio.Build.Dressing.PlacedProp[] props)
        {
            var layout = board.Layout();
            layout.Dressing = JsonSerializer.Deserialize<JsonElement>(PgmStudio.Build.Dressing.DressingJson.Serialize(new PgmStudio.Build.Dressing.DressingDoc { Props = [.. props] }));
            return layout;
        }
        var road = new PgmStudio.Build.Dressing.StrokeProp
        {
            Id = "road", Radius = 3, ClaimsGround = true, Points = [[-38, -25], [38, -25]], Pave = new PgmStudio.Build.Painting.SolidMaterial(Blocks.HardenedClay),
        };
        var (bare, paved) = (WorldBuilder.Build(Drawn().ToJson(), board.Intent()), WorldBuilder.Build(Drawn(road).ToJson(), board.Intent()));

        var kinds = Losses.Of(paved.Provenance).Where(loss => loss.By.Piece.Kind == PieceKinds.Stroke).Select(loss => loss.Piece.Kind).Distinct();
        await Assert.That(kinds.Except(PieceKinds.Paved)).IsEmpty();
        foreach (var use in PieceKinds.HouseUses)
        {
            var room = bare.Provenance.Every.Where(entry => bare.Provenance.Is(entry.Held.Piece, use)).ToList();
            await Assert.That(room).IsNotEmpty();
            foreach (var (cell, held) in room)
                foreach (var y in held.Courses.Courses())
                    await Assert.That(paved.World.GetBlock(cell.X, y, cell.Z)).IsEqualTo(bare.World.GetBlock(cell.X, y, cell.Z));
        }
        await Assert.That(paved.World.GetBlock(0, 7, -25).Id).IsEqualTo(Blocks.HardenedClay);
    }

    /// <summary>The board with a road straight across <paramref name="acrossZ"/>, paved in a block PGM leaves
    /// alone — which is what an ordinary road is.</summary>
    private static BuiltWorld Paved(ControlPointIntent point, int acrossZ = 0)
    {
        var layout = Field();
        layout.Dressing = JsonSerializer.Deserialize<JsonElement>(PgmStudio.Build.Dressing.DressingJson.Serialize(
            new PgmStudio.Build.Dressing.DressingDoc
            {
                Props =
                [
                    new PgmStudio.Build.Dressing.StrokeProp
                    {
                        Id = "road", Radius = 6, ClaimsGround = true,
                        Points = [[-20, acrossZ], [20, acrossZ]],
                        Pave = new PgmStudio.Build.Painting.SolidMaterial(Blocks.HardenedClay),
                    },
                ],
            }));
        return WorldBuilder.Build(layout.ToJson(), Probe with { ControlPoints = [point] });
    }

    // What a hill is: ground. If the pad floated the way a destroyable does, nobody could stand on it.
    [Test]
    public async Task The_block_over_the_pad_is_air_a_player_can_stand_in()
    {
        var built = Build(At(0, 0));
        var pad = built.Standing.PadOf(built.Intent.ControlPoints!.Single())!.Value;
        await Assert.That(built.World.GetBlock(pad.MinX + 3, pad.MinY + 1, pad.MinZ + 3).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task The_pad_is_level_across_its_whole_footprint()
    {
        var built = Build(At(0, 0));
        var pad = built.Standing.PadOf(built.Intent.ControlPoints!.Single())!.Value;
        await Assert.That(pad.Height).IsEqualTo(1);
    }

    // ── the map.xml the world produced ──────────────────────────────────────────────
    // The capture region has to contain the block a player standing on the pad occupies, or the point can
    // never be captured — PGM tests the block the player's feet are in.
    [Test]
    public async Task The_capture_region_holds_the_block_a_player_on_the_pad_occupies()
    {
        var built = Build(At(0, 0));
        var point = built.Intent.ControlPoints!.Single();
        var (pad, capture) = (built.Standing.PadOf(point)!.Value, built.Standing.CaptureOf(point)!.Value);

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
        var point = built.Intent.ControlPoints!.Single();
        var marker = built.Standing.MarkerOf(point)!.Value;

        await Assert.That(marker.MinY).IsGreaterThan(built.Standing.MaxHeight!.Value);
        var (block, data) = built.World.GetBlock(marker.MinX + 1, marker.MinY + 1, marker.MinZ + 1);
        await Assert.That(block).IsEqualTo(Blocks.Wool);
        await Assert.That(data).IsEqualTo(WoolColors.DamageOf(ObjectiveDefaults.ControlPointColor));
    }

    // The marker changes colour only if it is inside the region PGM paints in the owner's dye, and it may
    // not be inside the progress region: that display is a pie about the centre of its own bounds, so a
    // marker in it would sweep about a point in the sky instead of about the pad.
    [Test]
    public async Task The_owner_region_is_the_marker_and_does_not_touch_the_pad()
    {
        var built = Build(At(0, 0));
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        var point = map.ControlPoints.Single();
        var resolved = built.Intent.ControlPoints!.Single();
        await Assert.That(point.OwnerRegionId).IsNotEmpty();
        await Assert.That(Box(map, point.OwnerRegionId)).IsEqualTo(built.Standing.MarkerOf(resolved)!.Value);
        await Assert.That(built.Standing.MarkerOf(resolved)!.Value.MinY).IsGreaterThan(built.Standing.CaptureOf(resolved)!.Value.LastY);
    }

    // OB8: one box feeds the blocks and the region, so the region cannot miss its own pad.
    [Test]
    public async Task The_emitted_regions_are_the_boxes_the_world_laid()
    {
        var built = Build(At(0, 0));
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        var point = map.ControlPoints.Single();
        var resolved = built.Intent.ControlPoints!.Single();

        await Assert.That(Box(map, point.CaptureRegionId)).IsEqualTo(built.Standing.CaptureOf(resolved)!.Value);
        await Assert.That(Box(map, point.ProgressRegionId)).IsEqualTo(built.Standing.PadOf(resolved)!.Value);
    }

    // The whole board an agent asked for, read back off the exported map.
    [Test]
    public async Task A_centre_and_one_side_export_as_a_three_hill_koth_board()
    {
        // As an agent states it: the middle, and one side. The symmetry makes the third.
        var authored = Probe with
        {
            Symmetry = new Fold(FoldMode.Rot180),
            ControlPoints = [At(0, 0, "Middle"), At(0, 12, "Side")],
        };
        var built = WorldBuilder.Build(Field().ToJson(), authored);

        await Assert.That(built.Intent.ControlPoints!.Count(point => built.Standing.PadOf(point) is not null)).IsEqualTo(3);

        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        await Assert.That(map.ControlPoints.Count).IsEqualTo(3);
        await Assert.That(map.Gamemodes).IsEquivalentTo(new[] { "koth" });
        await Assert.That(map.Score!.Limit).IsEqualTo(3 * ObjectiveDefaults.ControlPointHoldSeconds);
        // Every one of them, or the board ends on the first capture.
        foreach (var point in map.ControlPoints)
        {
            await Assert.That(point.Required).IsFalse();
            await Assert.That(point.Element).IsEqualTo(ControlPointElement.King);
        }
    }

    private static BlockCuboid Box(PgmStudio.Pgm.MapXml map, string regionId)
    {
        var region = map.Regions[regionId];
        // A PGM cuboid's max is one past its last block.
        return BlockCuboid.FromLast((int)region.MinX!, (int)region.MinY!, (int)region.MinZ!,
                            (int)region.MaxX! - 1, (int)region.MaxY! - 1, (int)region.MaxZ! - 1);
    }
}
