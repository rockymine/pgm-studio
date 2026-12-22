using PgmStudio.Build.Lay;
namespace PgmStudio.Build.Sketch;

/// <summary>A step laid on the drawn ground before any standing shape, with the top it lays per layer and column.</summary>
/// <param name="Step">The step as the history names it.</param>
/// <param name="Tops">Per layer and column, the top laid, null keeping the drawn top.</param>
public sealed record FirstStep(GroundMove Step, IReadOnlyDictionary<(string Layer, int X, int Z), int?> Tops);
