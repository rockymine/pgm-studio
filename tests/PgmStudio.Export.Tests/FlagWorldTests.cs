using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.FlagPosts;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Vocabulary;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Tests;
using PgmStudio.Analysis.Scan;

namespace PgmStudio.Export.Tests;

/// <summary>
/// End-to-end King of the Flag: an intent carrying a flag → world + map.xml. PGM loads a flag only where a
/// banner stands at its starting post, so the claim worth proving is that every post the XML names is a block
/// the world stood a banner in — read back the way an import reads one — on ground a player stands on.
/// </summary>
public sealed class FlagWorldTests
{
    private static readonly TestBoard Board = new TestBoard(name: "Flag Probe").Land(-20, -20, 0, 0, 12);

    private static readonly string Field = Board.Layout().ToJson();

    private static readonly MapIntent Probe = Board.Intent();

    private static FlagIntent Flag(params FlagPostIntent[] posts) =>
        new() { Name = "Flag", Color = "yellow", Posts = [.. posts] };

    private static BuiltWorld Build(FlagIntent flag)
    {
        return WorldBuilder.Build(Field, Probe with { Flags = [flag] });
    }

    private static MapXml Written(BuiltWorld built)
    {
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));
    }

    // The rot_180 centre is the point (0, 0) itself, so a post there is its own image.
    private static readonly FlagPostIntent Centre = new() { Name = "Mid", At = new Pt(0, 0, 0) };
    private static readonly FlagPostIntent East = new() { Name = "East", At = new Pt(10.5, 0, 0.5), Yaw = 270 };

    [Test]
    public async Task Every_post_stands_a_banner_an_import_reads_back_in_the_flag_colour()
    {
        var built = Build(Flag(Centre, East));
        var posts = built.Intent.Flags!.Single().Posts;
        var banners = FeatureExtractors.Banners(AnvilRegion.FromWorld(built.World)).ToList();

        await Assert.That(posts.Count).IsEqualTo(3).Because("East gains its image under rot_180; Mid is its own");
        foreach (var post in posts)
        {
            var box = built.Standing.BannerOf(post)!.Value;
            var banner = banners.Single(found => (found.WorldX, found.WorldY, found.WorldZ) == (box.MinX, box.MinY, box.MinZ));
            await Assert.That(banner.Wall).IsFalse();
            await Assert.That(banner.Color).IsEqualTo("yellow");
            await Assert.That(banner.Facing).IsEqualTo(BlockGeometry.Standing(post.Yaw ?? 0));
        }
        await Assert.That(banners.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_banner_stands_on_ground_under_open_air()
    {
        var built = Build(Flag(Centre, East));

        foreach (var post in built.Intent.Flags!.Single().Posts)
        {
            var box = built.Standing.BannerOf(post)!.Value;
            await Assert.That(built.World.GetBlock(box.MinX, box.MinY, box.MinZ).Id).IsEqualTo(Blocks.StandingBanner);
            await Assert.That(built.World.GetBlock(box.MinX, box.MinY - 1, box.MinZ).Id).IsNotEqualTo(Blocks.Air);
            await Assert.That(built.World.GetBlock(box.MinX, box.MinY + 1, box.MinZ).Id).IsEqualTo(Blocks.Air);
        }
    }

    [Test]
    public async Task The_image_banner_faces_the_way_its_post_was_turned()
    {
        var built = Build(Flag(Centre, East));
        var image = built.Intent.Flags!.Single().Posts.Single(post => post.Name == "West");

        await Assert.That(image.Yaw).IsEqualTo(90.0);
        var box = built.Standing.BannerOf(image)!.Value;
        await Assert.That(built.World.GetBlock(box.MinX, box.MinY, box.MinZ).Data).IsEqualTo(4)
            .Because("a standing banner turned a quarter from south faces west");
    }

    // PGM looks at the block each point of the starting post is in, so the point has to be inside the banner.
    [Test]
    public async Task Every_post_point_the_map_names_is_inside_its_banner()
    {
        var built = Build(Flag(Centre, East));
        var flag = Written(built).Flags.Single();
        var boxes = built.Intent.Flags!.Single().Posts.Select(post => built.Standing.BannerOf(post)!.Value).ToList();

        await Assert.That(flag.Post!.Posts.Count).IsEqualTo(boxes.Count).Because("the map fans nothing the world did not");
        foreach (var (post, box) in flag.Post.Posts.Zip(boxes))
        {
            var point = post.Point!.Value;
            await Assert.That(((int)Math.Floor(point.X), (int)Math.Floor(point.Y), (int)Math.Floor(point.Z)))
                .IsEqualTo((box.MinX, box.MinY, box.MinZ));
        }
    }

    [Test]
    public async Task A_banner_is_written_in_the_dye_of_its_colour()
    {
        var tile = FlagPostRecipe.Build(new("red")).Parts.OfType<StampPart>().Single().Tiles!.Single();

        await Assert.That(tile.Get<fNbt.NbtInt>("Base")!.Value).IsEqualTo(1).Because("red dye is damage 1");
        await Assert.That(WoolColors.AtDyeDamage(WoolColors.DyeDamageOf("light_blue"))).IsEqualTo("light_blue");
    }

    [Test]
    public async Task A_team_flag_fans_to_the_other_team_whose_banner_is_in_that_team_colour()
    {
        var intent = Probe;
        var red = intent.Teams![0];
        var built = WorldBuilder.Build(Field,
            intent with { Flags = [new FlagIntent { Team = red.Id, Posts = [East] }] });
        var banners = FeatureExtractors.Banners(AnvilRegion.FromWorld(built.World)).ToList();
        var flags = built.Intent.Flags!;

        await Assert.That(flags.Count).IsEqualTo(2).Because("the other team gains its image of a team's flag");
        foreach (var flag in flags)
        {
            var box = built.Standing.BannerOf(flag.Posts.Single())!.Value;
            var banner = banners.Single(found => (found.WorldX, found.WorldY, found.WorldZ) == (box.MinX, box.MinY, box.MinZ));
            await Assert.That(banner.Color).IsEqualTo(WoolColors.Nearest(intent.Teams.Single(team => team.Id == flag.Team).Color));
        }
        var map = Written(built);
        await Assert.That(map.FlagNets.Count).IsEqualTo(2);
        await Assert.That(map.Flags.Select(flag => flag.Owner)).IsEquivalentTo(map.Teams.Select(team => team.Id));
    }
}
