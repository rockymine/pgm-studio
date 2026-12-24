using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent.Tests;

/// <summary>The id a piece of an intent has in the build log.</summary>
public sealed class PieceNamesTests
{
    private static WoolIntent Wool(string unit, int image) => new() { Stamp = new PieceId(PieceKinds.WoolRoom, unit, image) };

    [Test]
    public async Task A_stated_id_is_kept()
    {
        var intent = PieceNames.Assign(new MapIntent { Wools = [Wool("west", 0), Wool("west", 1)] });

        await Assert.That(intent.Wools!.Select(wool => wool.Stamp.ToString())).IsEquivalentTo(new[] { "woolRoom:west#0", "woolRoom:west#1" });
    }

    [Test]
    public async Task A_room_is_called_by_its_own_name_and_by_the_id_of_its_house()
    {
        var intent = new MapIntent { Wools = [Wool("west", 0) with { Id = "wool-west" }, Wool("east", 0) with { Id = "wool-east" }] };
        var house = PieceWord.Of("house:woolRoom:west#0");

        await Assert.That(PieceNames.Called(intent, [PieceWord.Of("wool-west")])).Contains(house);
        await Assert.That(PieceNames.Called(intent, [house])).Contains(PieceWord.Of("woolRoom:west#0"));
        await Assert.That(PieceNames.Called(intent, [PieceWord.Of("wool-east")])).DoesNotContain(house);
    }

    [Test]
    public async Task Two_pieces_stating_one_id_get_an_id_each_and_stay_images_of_their_own_unit()
    {
        var intent = PieceNames.Assign(new MapIntent { Wools = [Wool("west", 0), Wool("west", 1), Wool("west", 0), Wool("west", 1)] });

        await Assert.That(intent.Wools!.Select(wool => wool.Stamp.Unit)).IsEquivalentTo(new[] { "west", "west", "west-2", "west-2" });
        await Assert.That(intent.Wools!.Select(wool => wool.Stamp.Image)).IsEquivalentTo(new[] { 0, 1, 0, 1 });
    }

    [Test]
    public async Task A_piece_without_an_id_is_named_by_its_place_in_the_list()
    {
        var flag = new FlagIntent { Posts = [new FlagPostIntent(), new FlagPostIntent()] };
        var intent = PieceNames.Assign(new MapIntent { Wools = [new WoolIntent(), new WoolIntent()], Flags = [flag, flag] });

        await Assert.That(intent.Wools!.Select(wool => wool.Stamp.Unit)).IsEquivalentTo(new[] { "0", "1" });
        await Assert.That(intent.Flags!.SelectMany(each => each.Posts).Select(post => post.Stamp.Unit)).IsEquivalentTo(new[] { "0-0", "0-1", "1-0", "1-1" });
    }
}
