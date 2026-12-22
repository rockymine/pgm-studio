namespace PgmStudio.Vocabulary.Tests;

/// <summary>The five faults of a field, each from a row over a small document.</summary>
public class FieldRowTests
{
    private sealed record Gate(string? Id, string? Color, double? Height, string? Leads);

    private static readonly FieldRow<Gate[], string?> Color = new("plan", "gates[].color", "colour", "XX1", Severity.Refusal,
        new WordOf(["red", "blue"]), gates => gates.Select((gate, at) =>
            new FieldPlace<string?>($"gates[{at}].color", gate.Color, $"gate '{gate.Id}'", [gate.Id ?? ""])), MustState: true);

    private static readonly FieldRow<Gate[], double?> Height = new("plan", "gates[].height", "height", "XX2", Severity.Complaint,
        new NumberIn("blocks", 0, 9, Above: true), gates => gates.Select((gate, at) =>
            new FieldPlace<double?>($"gates[{at}].height", gate.Height, $"gate '{gate.Id}'")));

    private static readonly FieldRow<Gate[], string?> Id = new("plan", "gates[].id", "id", "XX3", null,
        new OwnId(), gates => gates.Select((gate, at) => new FieldPlace<string?>($"gates[{at}].id", gate.Id, "a gate", [gate.Id ?? ""])),
        MustState: true, Ids: gates => [.. gates.Select(gate => gate.Id ?? "")]);

    private static readonly FieldRow<Gate[], string?> Leads = new("plan", "gates[].leads", "gate", "XX4", Severity.Complaint,
        new StatedId(), gates => gates.Select(gate => new FieldPlace<string?>("gates", gate.Leads, $"gate '{gate.Id}'", [gate.Id ?? ""])),
        Ids: gates => [.. gates.Select(gate => gate.Id ?? "")]);

    [Test]
    public async Task A_field_that_is_taken_answers_nothing()
    {
        Gate[] plan = [new("a", "red", 9, "b"), new("b", "blue", null, null)];

        await Assert.That(FieldCheck.Of<Gate[]>([Color, Height, Id, Leads], plan)).IsEmpty();
    }

    [Test]
    public async Task A_missing_field_and_a_foreign_word_are_two_faults_of_one_row()
    {
        var found = FieldCheck.Of<Gate[]>([Color], [new("a", "", 1, null), new("b", "pink", 1, null)]);

        await Assert.That(found.Select(finding => finding.Fault!.Kind)).IsEquivalentTo([FieldFaults.Required, FieldFaults.Unknown]);
        await Assert.That(found[1]).IsEqualTo(found[1] with { Rule = "XX1", Field = "gates[1].color", Severity = Severity.Refusal });
        await Assert.That(found[1].Fault).IsEqualTo(new FieldFault(FieldFaults.Unknown, "plan", "pink", "one of red, blue"));
        await Assert.That(found[1].Message).IsEqualTo("gate 'b' has the colour 'pink', which is not one of red, blue");
    }

    [Test]
    public async Task A_number_is_held_to_both_limits_and_measured()
    {
        var found = FieldCheck.Of<Gate[]>([Height], [new("a", "red", 0, null), new("b", "red", 9.5, null), new("c", "red", 1, null)]);

        await Assert.That(found.Select(finding => finding.Message)).IsEquivalentTo([
            "gate 'a' has a height of 0 blocks, not more than 0 blocks",
            "gate 'b' has a height of 9.5 blocks, more than 9 blocks"]);
        await Assert.That(found.All(finding => finding.Fault!.Kind == FieldFaults.OutOfRange)).IsTrue();
        await Assert.That(found[1].Measured).IsEqualTo(new Measurement(9.5, 0, 9));
    }

    [Test]
    public async Task A_text_is_held_to_its_reader_and_the_row_adds_its_reason()
    {
        var row = Color with { Takes = new TextThat("a whole number", text => int.TryParse(text, out _)), Reason = "the gate stays shut" };

        var found = FieldCheck.Of<Gate[]>([row], [new("a", "3", null, null), new("b", "three", null, null)]);

        await Assert.That(found.Select(finding => finding.Message)).IsEquivalentTo([
            "gate 'b' has the colour 'three', which is not a whole number: the gate stays shut"]);
        await Assert.That(found[0].Fault!.Kind).IsEqualTo(FieldFaults.Unknown);
    }

    [Test]
    public async Task An_id_stated_twice_is_answered_once_and_a_missing_one_where_it_is_missing()
    {
        var found = FieldCheck.Of<Gate[]>([Id], [new("a", null, null, null), new("a", null, null, null), new(null, null, null, null), new("", null, null, null)]);

        await Assert.That(found.Select(finding => (finding.Fault!.Kind, finding.Field!))).IsEquivalentTo([
            (FieldFaults.Duplicate, "gates[1].id"), (FieldFaults.Required, "gates[2].id"), (FieldFaults.Required, "gates[3].id")]);
        await Assert.That(found[0].Severity).IsNull();
    }

    [Test]
    public async Task One_unresolved_id_at_one_field_is_one_finding_with_every_subject()
    {
        var found = FieldCheck.Of<Gate[]>([Leads], [new("a", null, null, "z"), new("b", null, null, "z"), new("c", null, null, "a")]);

        await Assert.That(found.Count).IsEqualTo(1);
        await Assert.That(found[0].Subjects!).IsEquivalentTo(["a", "b"]);
        await Assert.That(found[0].Fault!.Takes).IsEqualTo("one of a, b, c");
        await Assert.That(found[0].Message).IsEqualTo("gate 'a' names the gate 'z', which the plan does not have, as does 1 other");
    }
}
