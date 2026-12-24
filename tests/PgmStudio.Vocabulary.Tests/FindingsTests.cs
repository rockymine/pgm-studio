using System.Text.Json;

namespace PgmStudio.Vocabulary.Tests;

/// <summary>
/// The answer every gate in the studio returns, and the questions it exists to answer once.
/// </summary>
public class FindingsTests
{
    private static readonly Finding Refusal = new("PL1", "there is no land to build");
    private static readonly Finding Complaint = new("PL3", "nothing wins the match", Severity.Complaint);

    /// <summary>
    /// <b>A count is not a verdict.</b> A gate reporting only refusals answers an empty list for a clean
    /// document, so <c>Count &gt; 0</c> reads as "refused" and happens to be right; a gate reporting complaints
    /// too answers a non-empty list for a document that is perfectly good, and the same expression blocks it.
    /// Both were being read the same way. <see cref="Findings.Refuses"/> is the question, and it is the whole
    /// reason this is a type rather than a list.
    /// </summary>
    [Test]
    public async Task A_complaint_alone_is_not_a_refusal_however_many_there_are()
    {
        var complaints = Findings.Of(Complaint, Complaint);

        await Assert.That(complaints.Count).IsEqualTo(2);
        await Assert.That(complaints.Refuses).IsFalse();
        await Assert.That(complaints.Refusals).IsEmpty();
        await Assert.That(complaints.All(finding => finding.Severity == Severity.Complaint)).IsTrue();

        var mixed = Findings.Of(Complaint, Refusal);
        await Assert.That(mixed.Refuses).IsTrue();
        await Assert.That(mixed.Refusals.Single().Rule).IsEqualTo("PL1");
    }

    /// <summary>An edit rides on the wire only where a gate stated one, and then in the document's own
    /// vocabulary: which document, the path, the operation, the value and the words.</summary>
    [Test]
    public async Task Suggestions_are_written_only_where_a_gate_states_one()
    {
        var wire = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var bare = JsonSerializer.Serialize(Complaint, wire);
        await Assert.That(bare).DoesNotContain("\"suggestions\"");

        var stated = Complaint with
        {
            Suggestions = [DocumentEdit.Of(DocumentNames.Layout, "modifiers", DocumentEdit.Add,
                new { id = "bench-a", op = "level", top = 12 }, "a bench")],
        };
        var json = JsonSerializer.Serialize(stated, wire);
        using var read = JsonDocument.Parse(json);
        var edit = read.RootElement.GetProperty("suggestions")[0];
        await Assert.That(edit.GetProperty("document").GetString()).IsEqualTo("layout");
        await Assert.That(edit.GetProperty("path").GetString()).IsEqualTo("modifiers");
        await Assert.That(edit.GetProperty("op").GetString()).IsEqualTo("add");
        await Assert.That(edit.GetProperty("value").GetProperty("op").GetString()).IsEqualTo("level");
        await Assert.That(edit.GetProperty("says").GetString()).IsEqualTo("a bench");
    }

    /// <summary>Nothing wrong is a value rather than an absence, so a gate with nothing to say never returns
    /// null and a caller never checks for it.</summary>
    [Test]
    public async Task Nothing_wrong_is_a_value()
    {
        await Assert.That(Findings.None.Count).IsEqualTo(0);
        await Assert.That(Findings.None.Refuses).IsFalse();
        await Assert.That(Findings.Of().Count).IsEqualTo(0);
        await Assert.That(Findings.None.Summary).IsEmpty();
    }

    /// <summary>Two gates over one document read as one answer, and neither loses its findings or their
    /// order.</summary>
    [Test]
    public async Task Two_gates_answers_join()
    {
        var joined = Findings.Of(Complaint).And(Findings.Of(Refusal));

        await Assert.That(joined.Select(finding => finding.Key)).IsEquivalentTo(new[] { "PL3", "PL1" });
        await Assert.That(joined.Refuses).IsTrue();
        await Assert.That(Findings.None.And(joined)).IsEqualTo(joined);
        await Assert.That(joined.And(Findings.None)).IsEqualTo(joined);
    }

    /// <summary>
    /// <b>A field is only findable if it says which document it is in.</b> A house style bound twice onto one
    /// sketch reports <c>doorHead.block</c> from either, and an author reading that cannot tell which of the two
    /// to fix — so a gate run over a sub-object roots what it found. A finding with no field of its own takes
    /// the root itself rather than <c>roomStyles.wool.</c> with nothing after it.
    /// </summary>
    [Test]
    public async Task A_gate_over_a_sub_object_roots_the_field_it_names()
    {
        var rooted = Findings.Of(
            new Finding("HS1", "not a stair", Field: "doorHead.block"),
            new Finding("HS2", "too short")).Under("roomStyles.wool");

        await Assert.That(rooted[0].Field).IsEqualTo("roomStyles.wool.doorHead.block");
        await Assert.That(rooted[1].Field).IsEqualTo("roomStyles.wool");

        // Everything else about each finding survives the rooting.
        await Assert.That(rooted[0].Rule).IsEqualTo("HS1");
        await Assert.That(rooted[1].Message).IsEqualTo("too short");
    }

    /// <summary>The one line beside the findings on the wire is every sentence, in order.</summary>
    [Test]
    public async Task The_summary_is_every_sentence()
    {
        await Assert.That(Findings.Of(Refusal, Complaint).Summary)
            .IsEqualTo("there is no land to build; nothing wins the match");
    }

    /// <summary>A derivation whose findings are the reasons its answer is no writes them as refusals — that is
    /// how it asks its own question — and hands them out as complaints, because nothing it says stops the work.
    /// The downgrade must touch the severity and nothing else; a rule id or a subject list lost on the way out
    /// would take the finding's whole point with it.</summary>
    [Test]
    public async Task Complaints_keep_everything_but_the_severity()
    {
        var refusal = new Finding("HJ2", "half on", Severity.Refusal, "wings", ["0", "1"], "G172");

        var carried = Findings.Of(refusal).AsComplaints();

        await Assert.That(carried.Refuses).IsFalse();
        await Assert.That(carried[0]).IsEqualTo(refusal with { Severity = Severity.Complaint });
    }

    /// <summary>A complaint downgraded again is the same complaint, so a boundary crossed twice does not have to
    /// know whether the one before it already ran.</summary>
    [Test]
    public async Task Downgrading_a_complaint_changes_nothing()
    {
        var already = Findings.Of(Complaint);

        await Assert.That(already.AsComplaints()).IsEquivalentTo(already);
    }

    /// <summary>
    /// <b>A decline is neither of the other two, and each question it is asked has a different answer.</b> It
    /// does not stop the work, so <see cref="Findings.Refuses"/> is false and it rides on the success. It is
    /// not a remark either: the one thing it says is that a piece of what the author posted is gone.
    /// </summary>
    [Test]
    public async Task A_decline_stops_nothing_and_is_not_a_remark()
    {
        var declined = new Finding("DR-SITE", "boulder 'b1' has no ground at (8, 24)", Severity.Decline,
            Subjects: ["b1"]);

        var carried = Findings.Of(Complaint, declined);

        await Assert.That(carried.Refuses).IsFalse();
        await Assert.That(carried.Refusals).IsEmpty();
        await Assert.That(carried.Single(finding => finding.Severity == Severity.Decline)).IsEqualTo(declined);
    }

    /// <summary>Downgrading at a boundary leaves a decline alone. The operation says "none of these stops the
    /// work", which a decline already does not — rewriting it as a complaint would lose the only thing it
    /// carries, and the boundary that runs it is not the place that knows what was dropped.</summary>
    [Test]
    public async Task Downgrading_leaves_a_decline_a_decline()
    {
        var declined = new Finding("DR-KEEP", "tree 't5' stands in a door's approach", Severity.Decline);

        await Assert.That(Findings.Of(declined).AsComplaints()[0].Severity).IsEqualTo(Severity.Decline);
    }

    /// <summary>A finding goes onto the wire under the keys <c>docs/refusals.md</c> states, and writes the
    /// optional ones only when it has something to say — so a reader never has to tell an absent subject from
    /// an empty one. The record itself is what is serialized, wherever it is serialized, so there is no second
    /// rendering that could answer different keys.</summary>
    [Test]
    public async Task The_wire_keys_are_the_documented_ones()
    {
        var bare = Keys(Refusal);
        await Assert.That(bare.Keys.Order()).IsEquivalentTo(new[] { "message", "name", "rule", "severity" });
        await Assert.That(bare["severity"].GetString()).IsEqualTo("refusal");

        var full = Keys(new Finding("HJ2", "half on", Severity.Complaint, "wings", ["0", "1"], "G172")
        {
            Name = "wing half on", Group = CriteriaGroups.Pieces, Stage = BuildStages.Populate, Blocks = FoundBlocks.Of([(1, 2, 3)]),
        });
        await Assert.That(full.Keys.Order())
            .IsEquivalentTo(new[] { "blocks", "cites", "field", "group", "message", "name", "rule", "severity", "stage", "subjects" });
        await Assert.That(full["severity"].GetString()).IsEqualTo("complaint");
        await Assert.That(full["cites"].GetString()).IsEqualTo("G172");
        await Assert.That(full["blocks"].EnumerateObject().Select(part => part.Name)).IsEquivalentTo(["count", "min", "max", "listed"]);
    }

    /// <summary>The two computed properties are answers to questions the wire already carries — the subjects
    /// and the severity — so writing them would put a second copy of each on the wire, free to disagree with
    /// the field it was derived from.</summary>
    [Test]
    public async Task The_computed_answers_are_not_written()
    {
        var keys = Keys(new Finding("HJ2", "half on", Severity.Complaint, Subjects: ["0"])).Keys;

        await Assert.That(keys).DoesNotContain("subjectIds");
        await Assert.That(keys).DoesNotContain("refuses");
    }

    [Test]
    public async Task A_finding_takes_the_name_and_the_group_its_rule_states()
    {
        var finding = new Finding(DressingRules.SiteNotLevel, "the ground rises under a house");

        await Assert.That((finding.Name, finding.Group)).IsEqualTo(("site not level", (string?)CriteriaGroups.Pieces));
        await Assert.That(new Finding("ZZ9", "no such rule").Name).IsEqualTo("ZZ9");
    }

    [Test]
    public async Task A_finding_without_an_id_carries_its_name_alone_and_keeps_its_verdict()
    {
        var finding = new Finding(null, "monument left to break fails red", Severity.Refusal) { Name = "monument left to break" };

        await Assert.That(Keys(finding).Keys).DoesNotContain("rule");
        await Assert.That((finding.Key, finding.Severity)).IsEqualTo(("monument left to break", (Severity?)Severity.Refusal));
        await Assert.That(finding.Line).IsEqualTo("refusal monument left to break: fails red");
    }

    [Test]
    public async Task The_line_names_the_verdict_the_rule_the_message_and_the_field()
    {
        var finding = new Finding("HJ2", "it is half on", null, "wings") { Name = "wing half on" };

        await Assert.That(finding.Line).IsEqualTo("report wing half on (HJ2): it is half on (wings)");
    }

    [Test]
    public async Task Blocks_are_counted_boxed_and_listed_up_to_a_number()
    {
        var found = FoundBlocks.Of([(3, 9, 1), (1, 8, 4), (2, 7, 2)], most: 2)!;

        await Assert.That(found.Count).IsEqualTo(3);
        await Assert.That(found.Min).IsEquivalentTo([1, 7, 1]);
        await Assert.That(found.Max).IsEquivalentTo([3, 9, 4]);
        await Assert.That(found.Listed.Select(block => string.Join(' ', block))).IsEquivalentTo(["3 9 1", "1 8 4"]);
        await Assert.That(FoundBlocks.Of([])).IsNull();
    }

    [Test]
    public async Task A_finding_reads_back_off_the_wire_as_it_was_written()
    {
        var wire = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var finding = new Finding(null, "ice", Severity.Complaint) { Name = "ice together", Group = CriteriaGroups.Blocks, Stage = BuildStages.Paint };

        await Assert.That(JsonSerializer.Deserialize<Finding>(JsonSerializer.Serialize(finding, wire), wire)).IsEqualTo(finding);
    }

    /// <summary>One finding as the keys a caller reads, under the web defaults every serializer in the studio
    /// uses.</summary>
    private static Dictionary<string, JsonElement> Keys(Finding finding) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            JsonSerializer.Serialize(finding, new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;

    [Test]
    [Arguments(null)]
    [Arguments(Severity.Refusal)]
    [Arguments(Severity.Complaint)]
    public async Task A_verdict_read_back_from_JSON_is_the_one_written(Severity? verdict)
    {
        var wire = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var finding = new Finding("EX13", "said", verdict, Field: "wools");

        await Assert.That(JsonSerializer.Deserialize<Finding>(JsonSerializer.Serialize(finding, wire), wire)).IsEqualTo(finding);
    }
}
