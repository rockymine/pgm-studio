using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>
/// The rules about a room the export stamps, asked of the room it resolves for each spawn and wool: whether the
/// room frames at all on its region (<c>WX2</c>, <c>WX12</c>, <c>WX3</c>, <c>WX4</c>, <c>WX6</c>), whether its
/// pad moved to keep clear of the walls (<c>WX4</c>), whether its iron finds a place (<c>WX8</c>), whether the
/// chests and seats its house states stand on the floor inside its walls (<c>WX15</c>, <c>WX16</c>) and whether a
/// spawn room seats a monument for every wool its team captures (<c>WX17</c>, whether its house states the
/// seats or the room derives them). A room that refuses still builds, as the default room around its marker and with the interior it
/// derives, which is what makes the refusal worth saying.
///
/// <para>Each unit is asked once, by its authored image, against the shell the map binds for its kind.</para>
/// </summary>
public static class RoomCheck
{
    /// <summary>What the intent's rooms break, each resolved under the shell <paramref name="shells"/> binds
    /// for its kind.</summary>
    public static Findings Check(MapIntent intent, RoomShells shells, Func<WoolIntent, IReadOnlyList<StatedDoor>>? doorsOf = null)
    {
        var findings = new List<Finding>();
        var wools = intent.Wools ?? [];

        foreach (var wool in wools.Where(wool => Authored(wool.Stamp)))
        {
            var style = RoomStyleScope.StyleOf(wool.House, shells.Wool, HouseStyle.Wool);
            var frame = RoomFraming.ResolvedWool(wool, style, doorsOf?.Invoke(wool) ?? wool.Doors, out var raised);
            findings.AddRange(raised.Select(finding => Named(finding, "wool", wool.Id)));
            if (frame is null) continue;
            findings.AddRange(Placed(wool.Id, wool.House, frame, wool.Spawn, wools.Where(image => SameUnit(image.Stamp, wool.Stamp)).Select(image => image.Id)));
            findings.AddRange(Built("wool", wool.Id, wool.House, frame with { Reflected = wool.Reflected }, 0).Refused);
        }

        foreach (var spawn in intent.Spawns.Where(spawn => Authored(spawn.Stamp)))
        {
            var style = RoomStyleScope.StyleOf(spawn.House, shells.Spawn, HouseStyle.Spawn);
            var room = RoomFraming.ResolvedSpawn(spawn, style, out var raised);
            findings.AddRange(raised.Select(finding => Named(finding, "spawn", spawn.Id)));
            if (room is null) continue;
            findings.AddRange(Placed(spawn.Id, spawn.House, room.Frame, spawn.Point,
                intent.Spawns.Where(image => SameUnit(image.Stamp, spawn.Stamp)).Select(image => image.Id)));
            foreach (var iron in room.Iron.Where(iron => !iron.Placeable))
                findings.Add(new Finding(RoomFrameRules.IronFit,
                    $"iron at ({iron.MarkerX}, {iron.MarkerZ}) in the room of spawn '{spawn.Id}' has no place for its "
                    + $"{RoomFrames.IronSpan} by {RoomFrames.IronSpan} cube inside its region and at least "
                    + $"{RoomFrames.IronGap} blocks from the room", Severity.Complaint, Subjects: [spawn.Id]));

            var captured = Captured(wools, spawn.Team);
            var built = Built("spawn", spawn.Id, spawn.House, room.Frame with { Reflected = spawn.Reflected }, captured);
            findings.AddRange(built.Refused);
            if (built.Stated || room.Frame.Doors.Count == 0) continue;
            var seats = built.Interior.Monuments.Count;
            if (captured > seats)
                findings.Add(new Finding(RoomFrameRules.MonumentSeatsStated,
                    $"the room of spawn '{spawn.Id}' seats {seats} wool monuments, less than the {captured} wools its "
                    + "team captures", Subjects: [spawn.Id]));
        }
        return findings;
    }

    /// <summary>The interior a room is built with, or null where the intent has no room by that id.</summary>
    public static BuiltInterior? Interior(MapIntent intent, string id, RoomShells shells,
        Func<WoolIntent, IReadOnlyList<StatedDoor>>? doorsOf = null)
    {
        var wools = intent.Wools ?? [];
        if (intent.Spawns.FirstOrDefault(spawn => spawn.Id == id) is { } spawn)
            return Built("spawn", spawn.Id, spawn.House, RoomFraming.SpawnRoom(spawn, shells.Spawn).Frame,
                         Captured(wools, spawn.Team));
        if (wools.FirstOrDefault(wool => wool.Id == id) is { } wool)
            return Built("wool", wool.Id, wool.House, RoomFraming.WoolFrame(wool, shells.Wool, doorsOf?.Invoke(wool)), 0);
        return null;
    }

    /// <summary>The interior a room's <paramref name="house"/> holds inside <paramref name="frame"/>, and the
    /// refusals its stated cells raise: one off the floor or two on one cell, and fewer seats stated than the
    /// <paramref name="seated"/> wools the room must seat.</summary>
    private static BuiltInterior Built(string kind, string id, RoomHouse? house, RoomFrame frame, int seated)
    {
        var interior = RoomHouse.Interior(house, frame, out var refusal);
        var refused = new List<Finding>();
        if (refusal is not null) refused.Add(Named(refusal, kind, id));
        var spawn = kind == "spawn";
        if (spawn && house?.Monuments is { } stated && stated.Count < seated)
            refused.Add(new Finding(RoomFrameRules.MonumentSeatsStated,
                $"the house of spawn '{id}' states {stated.Count} monument seats, less than the {seated} wools its "
                + "team captures", Field: "house.monuments", Subjects: [id]));
        return new BuiltInterior(frame, interior, seated, (spawn ? house?.Monuments : house?.Chests) is not null, refused);
    }

    private static int Captured(IReadOnlyList<WoolIntent> wools, string team) =>
        wools.Count(wool => wool.Monuments.Any(monument => monument.Team == team));

    private static bool Authored(PieceId stamp) => string.IsNullOrEmpty(stamp.Kind) || stamp.Image == 0;

    private static Finding Named(Finding raised, string kind, string id) =>
        raised with { Message = $"the {kind} room of '{id}' {raised.Message}", Subjects = [id] };

    private static bool SameUnit(PieceId image, PieceId authored) =>
        !string.IsNullOrEmpty(authored.Kind) && image.Identity == authored.Identity;

    private static IEnumerable<Finding> Placed(string id, RoomHouse? house, RoomFrame frame, Pt marker, IEnumerable<string> images)
    {
        var (atX, atZ) = PositionSnap.SnapHalfXZ(marker.X, marker.Z);
        (atX, atZ) = SpawnPad.SameParity(atX, atZ);
        var stated = new List<StatedRect>
        {
            new(LayoutRoles.RoomPlan, frame.Footprint, Name: id),
            new(LayoutRoles.RoomInside, frame.Wall > 0 ? frame.Interior : frame.Footprint.Grown(RoomFrames.PadWallClearance), Name: id),
            new(LayoutRoles.RoomPad, SpawnPad.Asked(atX, atZ, frame.Pad.Size), Name: id),
        };
        stated.AddRange((house?.Rects() ?? []).Skip(1).Select(wing => new StatedRect(LayoutRoles.RoomWing, RegionSpan.Blocks(wing), Name: id)));
        if (house?.Bounds is null) stated.Add(new(LayoutRoles.RoomBuilding, frame.Footprint, Name: id));
        return StatedCheck.Of(stated).Select(finding => finding.Rule == RoomFrameRules.PadClearance ? OnEveryImage(finding, id, images) : finding);
    }

    private static Finding OnEveryImage(Finding pad, string id, IEnumerable<string> images)
    {
        var units = images.Where(image => image.Length > 0).Distinct().ToList();
        if (!units.Contains(id)) units.Insert(0, id);
        var others = units.Where(unit => unit != id).ToList();
        return pad with
        {
            Message = $"{pad.Message}; the pad is moved inward" + (others.Count == 0 ? "" : $", as in every image of it ({string.Join(", ", others.Select(other => $"'{other}'"))})"),
            Subjects = units,
        };
    }
}

/// <summary>The interior a room is built with, as <see cref="RoomCheck.Interior"/> answers it: the
/// <see cref="Frame"/> it stands in, its chests and seats, the wools it must seat, whether its house states the
/// list its kind holds — a wool room's chests, a spawn room's seats — and what the stated cells refuse.</summary>
public sealed record BuiltInterior(RoomFrame Frame, RoomInterior Interior, int Seated, bool Stated, Findings Refused);
