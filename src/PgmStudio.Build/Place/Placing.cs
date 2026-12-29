using PgmStudio.Measures;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>One thing a piece is asked before it stands.</summary>
/// <param name="Name">What is asked, in words.</param>
/// <param name="Holds">Whether the thing may stand; a no names why.</param>
public sealed record Question(string Name, Func<Placing, bool> Holds);

/// <summary>The copies of one thing that are asked whether they may stand.</summary>
/// <param name="site">Where they are asked.</param>
/// <param name="copies">The thing and its images, as stated.</param>
/// <param name="ready">Each with its blocks.</param>
public sealed class Placing(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
{
    private readonly List<Finding> declined = [];
    private IReadOnlyList<PieceSite>? seats;
    private IReadOnlyList<HouseSite>? buildings;

    /// <summary>Where they are asked.</summary>
    public BuildSite Site => site;

    /// <summary>Each image with its blocks.</summary>
    public IReadOnlyList<ReadyPiece> Ready => ready;

    /// <summary>The rules the map changes for this thing.</summary>
    public IReadOnlyList<StatedRule>? Rules => StatedRule.About(site.Rules, copies[0].Id.Kind, copies[0].Use, copies[0].Id.Unit, copies[0].Recipe);

    /// <summary>What the thing states.</summary>
    public object? Settings => copies[0].Settings;

    /// <summary>The images of a piece, seated.</summary>
    public IReadOnlyList<PieceSite> Seats => seats ??= [.. ready.Select(piece => new PieceSite((PlacedPiece)Settings!, piece))];

    /// <summary>The images of a building, seated.</summary>
    public IReadOnlyList<HouseSite> Buildings => buildings ??= [.. copies.Select(piece => HouseSite.Of(site, piece)!)];

    /// <summary>What only complains.</summary>
    public List<Finding> Remarks { get; } = [];

    /// <summary>Takes why the thing may not stand, and answers false.</summary>
    public bool Declines(Finding why)
    {
        declined.Add(why);
        return false;
    }

    /// <summary>Whether every question of <paramref name="recipe"/> holds, telling the answers.</summary>
    public bool Passes(Recipe recipe)
    {
        if (Settings is not PlacedPiece || recipe.Asks is null) return true;
        var passed = recipe.Asks.All(question => question.Holds(this));
        if (passed || recipe.SaysOfTheRefused) site.Placed.Answers.AddRange(Remarks);
        site.Placed.Answers.AddRange(declined);
        return passed;
    }
}
