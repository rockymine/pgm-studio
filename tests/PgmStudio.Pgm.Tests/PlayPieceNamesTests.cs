using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

/// <summary>A play piece is found under the id it is moved by and under its id in the build record.</summary>
public sealed class PlayPieceNamesTests
{
    private static readonly MapIntent Intent = new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Id = "spawn-red", Team = "red", X = -10, Z = 0, Height = new Height.Absolute(1), Protection = [PieceArea.Rectangle(-14, -4, -6, 4)] },
            new SpawnIntent { Id = "spawn-blue", Team = "blue", X = 10, Z = 0, Height = new Height.Absolute(1), Protection = [PieceArea.Rectangle(6, -4, 14, 4)] },
        ],
        Wools = [new WoolIntent { Id = "wool-red", Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-10, 1, 20)) }],
    };

    [Test]
    [Arguments("spawn-blue", "house:spawn:spawn-blue#0")]
    [Arguments("spawn-blue", "spawnPoint:spawn-blue#0")]
    [Arguments("spawnPoint:spawn-blue#0", "spawn-blue")]
    [Arguments("spawn:spawn-red", "spawnPoint:spawn-red#0")]
    [Arguments("wool-red", "woolSpawn:wool-red#0")]
    [Arguments("wool-red", "chest:woolRoom:wool-red#0")]
    public async Task Either_name_finds_the_other(string asked, string other)
    {
        var called = PieceNames.Called(Intent, [PieceWord.Of(asked)]);
        await Assert.That(called.Any(PieceWord.Of(other).Meets)).IsTrue();
        await Assert.That(called.Any(PieceWord.Of(asked.Contains("red") ? "spawn-blue" : "spawn-red").Meets)).IsFalse();
    }

    [Test]
    public async Task An_id_of_the_record_with_its_image_is_that_one_piece()
    {
        var called = PieceNames.Called(Intent, [PieceWord.Of("marker:woolRoom:wool-red#0")]);

        await Assert.That(called).IsEquivalentTo(new[] { PieceWord.Of("marker:woolRoom:wool-red#0") });
    }

    [Test]
    [Arguments("marker:woolRoom:wool-red#0")]
    [Arguments("woolSpawn:wool-red#0")]
    [Arguments("chest:woolRoom:wool-red#0")]
    public async Task A_name_of_the_map_finds_everything_built_for_it(string built) =>
        await Assert.That(PieceNames.Called(Intent, [PieceWord.Of("wool-red")]).Any(PieceWord.Of(built).Meets)).IsTrue();

    [Test]
    public async Task A_name_no_play_piece_has_stands_for_itself() =>
        await Assert.That(PieceNames.Called(Intent, [PieceWord.Of("house:kiosk#0")])).IsEquivalentTo(new[] { PieceWord.Of("house:kiosk#0") });

    [Test]
    public async Task A_piece_holds_the_blocks_inside_its_region()
    {
        var room = PlayPieces.Of(Intent).First(piece => piece.Id == "spawn-red");
        await Assert.That(room.Holds((-14, 3))).IsTrue();
        await Assert.That(room.Holds((-6, 0))).IsFalse().Because("a max is one past the last block");
        await Assert.That(PlayPieces.Of(Intent).First(piece => piece.Kind == PieceKinds.SpawnPoint).Holds((-14, 0))).IsFalse();
    }
}
