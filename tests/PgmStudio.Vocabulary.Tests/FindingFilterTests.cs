namespace PgmStudio.Vocabulary.Tests;

/// <summary>Which findings a filter keeps, and the one order every list comes in.</summary>
public class FindingFilterTests
{
    private static Finding About(string? subject, Severity? severity = Severity.Complaint) =>
        new("PL3", $"{severity} about {subject}", severity, Subjects: subject is null ? null : [subject]);

    [Test]
    [Arguments("house:kiosk#1", "house:kiosk#1", true)]
    [Arguments("house:kiosk#1", "house:kiosk#0", false)]
    [Arguments("kiosk", "house:kiosk#1", true)]
    [Arguments("house:kiosk#1", "kiosk", true)]
    [Arguments("tree:kiosk", "house:kiosk#1", false)]
    [Arguments("marker:destroyable:0#0", "marker:destroyable:0#0", true)]
    [Arguments("lane 1 of red", "lane 1 of red", true)]
    [Arguments("kiosk", "kiosk-2", false)]
    public async Task A_piece_is_found_by_the_records_id_and_by_the_authors(string asked, string subject, bool kept)
    {
        await Assert.That(new FindingFilter([PieceWord.Of(asked)]).Takes(About(subject))).IsEqualTo(kept);
        await Assert.That(new FindingFilter([PieceWord.Of(asked)]).Takes(About(null))).IsFalse();
    }

    [Test]
    public async Task A_column_keeps_what_names_a_block_in_it_and_what_is_about_a_piece_standing_there()
    {
        var filter = new FindingFilter(Column: (30, 5), Standing: [PieceWord.Of("house:kiosk#0"), PieceWord.Of("build-17")]);
        var blocks = Enumerable.Range(0, 40).Select(x => (x, 9, 5)).ToList();

        await Assert.That(filter.Takes(About(null) with { Blocks = FoundBlocks.Of(blocks) })).IsTrue().Because("block 30 is one of them, though not listed");
        await Assert.That(filter.Takes(About(null) with { Blocks = FoundBlocks.Of(blocks.Take(30).ToList()) })).IsFalse();
        await Assert.That(filter.Takes(About("kiosk"))).IsTrue();
        await Assert.That(filter.Takes(About("build-17"))).IsTrue();
        await Assert.That(filter.Takes(About("30,5"))).IsTrue();
        await Assert.That(filter.Takes(About("house:kiosk#1"))).IsFalse();
        await Assert.That(filter.Takes(About("map"))).IsFalse();
    }

    [Test]
    public async Task Ground_that_covers_the_column_counts_only_by_the_blocks_a_finding_names()
    {
        var filter = new FindingFilter(Column: (30, 5), Standing: [PieceWord.Of("shape:land#0"), PieceWord.Of("house:kiosk#0")]);
        var elsewhere = FoundBlocks.Of([(90, 9, 90)]);

        await Assert.That(filter.Takes(About("shape:land#0") with { Blocks = elsewhere })).IsFalse();
        await Assert.That(filter.Takes(About("shape:land#0"))).IsTrue();
        await Assert.That(filter.Takes(About("house:kiosk#0") with { Blocks = elsewhere })).IsTrue();
    }

    [Test]
    public async Task A_stage_a_range_of_steps_and_a_block_keep_the_same_findings_as_filtering_by_hand()
    {
        var blocks = FoundBlocks.Of([(3, 9, 4), (4, 9, 4)]);
        Finding[] every =
        [
            About("a") with { Stage = BuildStages.Paint, Step = 4, Blocks = blocks },
            About("b") with { Stage = BuildStages.Populate, Step = 9 },
            About("c"),
        ];

        await Assert.That(new FindingFilter { Stages = new HashSet<string> { BuildStages.Populate } }.Of(every)).IsEquivalentTo(new[] { every[1] });
        await Assert.That(new FindingFilter { After = 4 }.Of(every)).IsEquivalentTo(new[] { every[1] });
        await Assert.That(new FindingFilter { Through = 4 }.Of(every)).IsEquivalentTo(new[] { every[0] });
        await Assert.That(new FindingFilter { Block = (x, _, _) => x == 4 }.Of(every)).IsEquivalentTo(new[] { every[0] });
        await Assert.That(new FindingFilter { Runs = new HashSet<int> { 9 } }.Of(every)).IsEquivalentTo(new[] { every[1] });
        await Assert.That(new FindingFilter { OfKind = subject => subject == "c" }.Of(every)).IsEquivalentTo(new[] { every[2] });
    }

    [Test]
    public async Task The_words_narrow_together_and_none_keeps_every_finding()
    {
        Finding[] every = [About("a", null), About("b"), About("a"), About("a", Severity.Refusal), About("c", Severity.Decline)];

        await Assert.That(new FindingFilter().Of(every).Count).IsEqualTo(5);
        await Assert.That(new FindingFilter([PieceWord.Of("a")], Verdict: Verdicts.Report).Of(every)).IsEquivalentTo(new[] { every[0] });
        await Assert.That(new FindingFilter(Verdict: Verdicts.Decline).Of(every)).IsEquivalentTo(new[] { every[4] });
    }

    [Test]
    public async Task A_list_comes_worst_first_and_by_piece_inside_a_verdict()
    {
        Finding[] every = [About("a", null), About("wall:b#0"), About("a"), About(null), About("z", Severity.Refusal), About("c", Severity.Decline)];

        await Assert.That(Findings.InOrder(every).Select(finding => finding.Message)).IsEquivalentTo(
            new[] { every[4], every[5], every[3], every[2], every[1], every[0] }.Select(finding => finding.Message), TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
