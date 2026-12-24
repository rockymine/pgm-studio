using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays out the boxes of a team: the hub, and round it the spawn, the wools and the front line.</summary>
public static class TeamUnitAllocator
{
    /// <summary>The boxes of one team, the hub first, or null where it has no room for the others.</summary>
    /// <param name="envelope">What the board is drawn for.</param>
    /// <param name="rng">The draws of the board.</param>
    /// <param name="crossing">The crossing before the front line, or null for the least one.</param>
    public static IReadOnlyList<Box>? Allocate(ComposeEnvelope envelope, ComposeRng rng, CrossingDesign? crossing = null)
    {
        var frame = Frame.OfFold(envelope.Symmetry);
        int cell = envelope.Cell, lane = envelope.LaneWidth;
        var plan = UnitPlan.Sample(envelope, rng);
        var design = new HubDesign(lane, cell, rng);

        var spawn = SpawnBoxEmitter.Size(lane, ComposerNumbers.SpawnLane.MostCells(cell)).Area;
        var taken = spawn + envelope.BoxLand(ComposerNumbers.FrontLineLand) + plan.Wools.Count * envelope.BoxLand(ComposerNumbers.WoolLand);
        var size = design.Size(Math.Max(envelope.BoxLand(ComposerNumbers.HubLand), envelope.BoxLand() - taken));

        var frontDepth = lane + ComposerNumbers.FrontLineArms.LeastCells(cell);
        var fromAxis = (crossing?.HalfGapCells ?? ComposerNumbers.CrossingHalf.LeastCells(cell)) + frontDepth;
        var rect = frame.ToMap(ColumnRect.FromSize(-(size.Along / 2), fromAxis, size.Along, size.Depth));

        var drawn = design.Fill(rect.Width, rect.Depth) with { FlipV = UnitSide.Front.On(frame) == Side.North };
        var hub = LaidHub.Of(Hub(drawn), frame);
        var requests = new UnitRequests(envelope, rng).Sample(plan, size, frontDepth, hub?.Ground(hub.Front) ?? []);

        var seating = new UnitSeating(envelope, frame, rng);
        if (hub is not null && seating.Seat(hub, requests) is { } seated) return seated;
        return drawn.Form is CompoundForm.I || LaidHub.Of(Hub(new HubFill(CompoundForm.I)), frame) is not { } solid ? null : seating.Seat(solid, requests);

        Box Hub(HubFill fill) => new("hub", TeamRoles.Hub, rect, lane, fill);
    }
}
