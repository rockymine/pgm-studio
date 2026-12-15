namespace PgmStudio.Vocabulary.Tests;

public class WritingTests
{
    private static IEnumerable<string> Rules(string text, TextSurface surface) =>
        Writing.Check(text, surface).Select(fault => fault.Rule.Id);

    [Test]
    [Arguments("Folded first, because a mirrored board must answer one biome.")]
    [Arguments("A field sampled unfolded would put a forest against a desert.")]
    [Arguments("Without it the halves read as different ground.")]
    [Arguments("The biome, for the reason the painter folds.")]
    public async Task A_comment_giving_a_reason_is_a_fault(string text)
    {
        await Assert.That(Rules(text, TextSurfaces.CodeMemberSummary)).Contains(Writing.Reason.Id);
    }

    [Test]
    [Arguments("Like DressingScope, the field is map-wide.")]
    [Arguments("Reads the field unlike the theme scope.")]
    [Arguments("The same fold as the painter.")]
    public async Task A_comment_comparing_its_type_with_another_is_a_fault(string text)
    {
        await Assert.That(Rules(text, TextSurfaces.CodeMemberSummary)).Contains(Writing.Likeness.Id);
    }

    [Test]
    [Arguments("Shipped as B227.", true)]
    [Arguments("Open in TS40.", true)]
    [Arguments("Raised as G12.", true)]
    [Arguments("Refused under G2.", false)]
    [Arguments("Stored since M0031.", false)]
    [Arguments("Refused under ST10.", false)]
    public async Task A_task_id_is_a_fault_and_a_rule_id_is_not(string text, bool isFault)
    {
        await Assert.That(Rules(text, TextSurfaces.CodeMemberSummary).Contains(Writing.TaskId.Id)).IsEqualTo(isFault);
    }

    [Test]
    public async Task A_member_summary_holds_one_sentence_of_twenty_words()
    {
        await Assert.That(Rules("The layout's biome field, or null where it states none.", TextSurfaces.CodeMemberSummary)).IsEmpty();
        await Assert.That(Rules("Sets each biome. Leaves the rest.", TextSurfaces.CodeMemberSummary)).Contains(Writing.SentenceCount.Id);
        var long21 = string.Join(' ', Enumerable.Repeat("word", 21)) + ".";
        await Assert.That(Rules(long21, TextSurfaces.CodeMemberSummary)).Contains(Writing.Length.Id);
    }

    [Test]
    [Arguments("PGM floors the wool location itself.", true)]
    [Arguments("linq2db maps a null here.", true)]
    [Arguments("Suppresses CS8618 for the serializer.", true)]
    [Arguments("WebGL clears the buffer after each frame.", true)]
    [Arguments("Walk the cells in order.", false)]
    public async Task A_line_comment_names_an_outside_source(string text, bool names)
    {
        await Assert.That(Writing.ForeignSource.IsMatch(text)).IsEqualTo(names);
    }

    [Test]
    public async Task Every_shape_rule_is_listed_with_the_rules()
    {
        foreach (var rule in Writing.CommentShapeRules)
            await Assert.That(Writing.Rules).Contains(rule);
    }
}
