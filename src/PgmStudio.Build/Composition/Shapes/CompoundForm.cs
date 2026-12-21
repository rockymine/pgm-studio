namespace PgmStudio.Build.Composition.Shapes;

/// <summary>The one list of forms a <see cref="Compound"/> takes, read by topology alone and never by width
/// (docs/generator/model.md §4).</summary>
public enum CompoundForm
{
    /// <summary>A straight bar: one rectangle, or a lane straight to its room.</summary>
    I,
    /// <summary>One turn: a spine with one arm, or a lane with one bend.</summary>
    L,
    /// <summary>Two turns the same way round, a staircase with two notches.</summary>
    Z,
    /// <summary>A path folded back on itself round a bay, entering and ending on one edge.</summary>
    Scythe,
    /// <summary>Two bars bridged by the room between them, the room holding the ground in one piece.</summary>
    Clamp,
    /// <summary>A spine with two arms and the bay between them, a room docked flush on the spine.</summary>
    U,
    /// <summary>The U whose room caps its own short stub, lifted off the spine.</summary>
    H,
    /// <summary>Four bars round one enclosed hole.</summary>
    Donut,
    /// <summary>A spine with three or more arms, a comb.</summary>
    E,
    /// <summary>A ring whose bottom bar runs longer than the loop, so the loop slides along it.</summary>
    P,
    /// <summary>A ring with an L docked on its edge: one hole and an open bay a front line seals.</summary>
    G,
    /// <summary>A ring with a U docked on its edge, its bay the second hole behind a solid wall.</summary>
    DoubleHole,
    /// <summary>Two loops on one baseline, their holes kept apart by an open channel.</summary>
    TwoU,
}

/// <summary>The forms by their arms, and each form's word on the wire.</summary>
public static class CompoundForms
{
    /// <summary>The form of a spine carrying at least one arm: one is an L, two a U, more an E.</summary>
    public static CompoundForm SpineWith(int arms) => arms switch
    {
        < 1 => throw new ArgumentOutOfRangeException(nameof(arms), arms, "a spine form carries at least one arm."),
        1 => CompoundForm.L,
        2 => CompoundForm.U,
        _ => CompoundForm.E,
    };

    /// <summary>How many arms a spine form carries, which is zero for a form that is no spine.</summary>
    public static int Arms(this CompoundForm form) => form switch
    {
        CompoundForm.L => 1,
        CompoundForm.U => 2,
        CompoundForm.E => 3,
        _ => 0,
    };

    /// <summary>The form's lowercase word, as browse filters, the catalogue and stored board rows carry it.</summary>
    public static string Word(this CompoundForm form) => form switch
    {
        CompoundForm.DoubleHole => "double-hole",
        CompoundForm.TwoU => "two-u",
        _ => form.ToString().ToLowerInvariant(),
    };
}
