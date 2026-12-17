using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>One thing on a board as the build reads it: its id, its kind (<see cref="ThingKinds"/>) and the layers
/// its columns are written under. A stated thing's layers are those naming it; a derived one writes under its own
/// id.</summary>
/// <param name="Id">What its layers, its provenance and its stages name it by.</param>
/// <param name="Kind">A structure, a prop or a schematic.</param>
/// <param name="Layers">The layer ids its column runs carry.</param>
public sealed record BoardThing(string Id, string Kind, IReadOnlyList<string> Layers)
{
    /// <summary>The family a thing's claims name in the build record, its id the unit.</summary>
    public const string StampKind = StampKinds.Thing;
}
