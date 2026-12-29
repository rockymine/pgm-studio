using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Intent.Tests;

/// <summary>A stated monument without a name is named the way its copy for the other team is.</summary>
public sealed class UnnamedMonumentTests
{
    private static readonly PieceId Goal = new("destroyable", "gate", 0);

    private static MapIntent Board(params DestroyableIntent[] goals) => new()
    {
        Teams = [new TeamDef { Id = "red", Name = "Red" }, new TeamDef { Id = "blue", Name = "Blue" }],
        Symmetry = new Fold(FoldMode.MirrorX, 0.5, 0.5),
        Destroyables = [.. goals],
    };

    [Test]
    public async Task An_unnamed_monument_gets_the_name_its_copy_gets()
    {
        var played = Board(new DestroyableIntent { Owner = "red", Stamp = Goal, Anchor = new Pt(-20, 0, 0) }).Played();

        var names = played.Destroyables!.ToDictionary(goal => goal.Owner, goal => goal.Name);
        await Assert.That(names["red"]).IsEqualTo("Red Monument");
        await Assert.That(names["blue"]).IsEqualTo("Blue Monument");
    }
}
