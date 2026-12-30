using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class NeckCriteriaTests
{
    [Test]
    public async Task A_corridor_between_two_wide_squares_reads_as_a_neck_a_sixth_as_wide_as_the_land_beyond()
    {
        var land = Columns.Of([new ColumnRect(0, 0, 19, 19), new ColumnRect(19, 8, 39, 11), new ColumnRect(39, 0, 58, 19)]);
        var line = Enumerable.Range(0, 58).Select(x => new Column(x, 9)).ToList();

        var breadth = Extent.Breadth(land, line, Necks.Reach);
        var neck = Necks.Find(breadth);

        await Assert.That(breadth[29]).IsEqualTo(3);
        await Assert.That(neck).IsNotNull();
        await Assert.That(neck!.Width).IsEqualTo(3);
        await Assert.That(neck.Wider).IsGreaterThanOrEqualTo(NeckCriteria.Contrast * neck.Width);
    }

    [Test]
    public async Task Land_as_wide_all_the_way_has_no_neck()
    {
        var land = Columns.Of(new ColumnRect(0, 0, 60, 19));

        var neck = Necks.Find(Extent.Breadth(land, [.. Enumerable.Range(0, 60).Select(x => new Column(x, 9))], Necks.Reach));

        await Assert.That(neck).IsNull();
    }

    [Test]
    public async Task A_way_to_a_wool_through_a_corridor_a_sixth_as_wide_fails_and_one_over_level_breadth_passes()
    {
        async Task Judged(int corridorFrom, int corridorTo, bool met)
        {
            var land = Columns.Of([new ColumnRect(0, 0, 25, 25), new ColumnRect(25, corridorFrom, 45, corridorTo), new ColumnRect(45, 0, 70, 25)]);
            var places = land.Select(cell => new WalkPlace(cell.X, cell.Z, 10)).ToHashSet();
            var (record, world) = (new WorldProvenance(), new VoxelWorld());
            record.Lay([.. land.Select(cell => (cell.X, cell.Z))], 0, 9, new PieceId(PieceKinds.Shape, "land", 0), StampParts.Body);
            foreach (var cell in land) world.SetBlock(cell.X, 0, cell.Z, Blocks.Bedrock);
            var room = new PieceId(PieceKinds.WoolRoom, "room", 0);
            record.Lay([(3, 12)], 9, 9, room, StampParts.Body);
            var intent = new MapIntent
            {
                Spawns = [new SpawnIntent { Team = "blue", Stamp = new PieceId(PieceKinds.Spawn, "far", 0), X = 66.5, Z = 12.5, Height = new Height.Absolute(10) }],
                Wools = [new WoolIntent { Owner = "red", Stamp = room, Spawn = WoolSpawnIntent.At(new Pt(3.5, 10, 12.5)) }],
            };
            var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 70, 25), Clear: places.ToDictionary(place => place, _ => 3));

            var judged = CriteriaCatalogue.Judge(new Space(record, world, ground, Standing: Standing.Stated(intent)), NeckCriteria.All);

            await Assert.That(judged.Select(judgement => judgement.Met)).IsEquivalentTo([met]);
        }
        await Judged(corridorFrom: 11, corridorTo: 14, met: false);
        await Judged(corridorFrom: 0, corridorTo: 25, met: true);
    }
}
