using PgmStudio.Domain;

namespace PgmStudio.Pgm.Stepwise;

/// <summary>One step of a stepwise ground: a name, unique among a run's steps, and what it does — read the volume
/// as the steps before left it and the record of what they did, and write through its writer.</summary>
/// <param name="Name">The step's name, as the record and the row of stages name it.</param>
/// <param name="Lay">The step's work over the volume, the record so far and the step's writer.</param>
public sealed record GroundStep(string Name, Action<GroundVolume, GroundRecord, StepWriter> Lay);
