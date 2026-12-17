using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;
using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The sidecar that lets a recorded provenance survive a round trip through disk — written
/// beside the region files a build writes, read back by anything reading that same directory later.</summary>
public sealed class WorldProvenanceFileTests
{
    private static string TempDir() => Path.Combine(Path.GetTempPath(), $"provenance-{Guid.NewGuid():N}");

    [Test]
    public async Task A_region_with_no_sidecar_reads_back_null()
    {
        var dir = TempDir();
        Directory.CreateDirectory(dir);
        try { await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull(); }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_written_record_reads_back_every_claim()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.ClaimRect(-2, -2, 2, 2, 0, 5, ProvenancePass.Ground);
            written.ClaimRect(0, 0, 1, 1, 0, 5, ProvenancePass.Structure);   // overwrites the middle of the rect above
            written.AddStep(Stamps());
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir);
            await Assert.That(read).IsNotNull();
            await Assert.That(read!.StackAt(-2, -2).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Ground);
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(1, 1).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(2, 2).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Ground);
            await Assert.That(read.StackAt(9, 9)).IsEmpty();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Non_contiguous_runs_on_one_row_read_back_distinctly()
    {
        // Two separate Structure runs on the same Z with a Ground gap between them — the encoder has to
        // start a new run rather than bridging the gap.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.ClaimRect(0, 0, 10, 0, 0, 5, ProvenancePass.Ground);
            written.ClaimRect(0, 0, 1, 0, 0, 5, ProvenancePass.Structure);
            written.ClaimRect(7, 0, 8, 0, 0, 5, ProvenancePass.Structure);
            written.AddStep(Stamps());
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(1, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Ground);
            await Assert.That(read.StackAt(7, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(8, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(10, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Ground);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Write_creates_the_region_directory_if_it_does_not_exist_yet()
    {
        var dir = TempDir();
        try
        {
            WorldProvenanceFile.Write(new WorldProvenance(), dir);
            await Assert.That(Directory.Exists(dir)).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_written_owner_reads_back_unchanged()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.ClaimRect(0, 0, 3, 0, 0, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));
            written.AddStep(Stamps());
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Owner).IsEqualTo(new StampId("house", "d-h1", 0));
            await Assert.That(read.StackAt(3, 0).LastOrDefault().Owner).IsEqualTo(new StampId("house", "d-h1", 0));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Two_owners_touching_on_one_row_read_back_as_two_distinct_runs()
    {
        // Adjacent columns, both Structure, different owners — the encoder has to break the run on the
        // owner change even though the layer never changes, or the two claims read back fused.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.ClaimRect(0, 0, 4, 0, 0, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));
            written.ClaimRect(5, 0, 9, 0, 0, 5, ProvenancePass.Structure, new StampId("house", "d-h2", 0));
            written.AddStep(Stamps());
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Owner).IsEqualTo(new StampId("house", "d-h1", 0));
            await Assert.That(read.StackAt(5, 0).LastOrDefault().Owner).IsEqualTo(new StampId("house", "d-h2", 0));
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
            await Assert.That(read.StackAt(5, 0).LastOrDefault().Pass).IsEqualTo(ProvenancePass.Structure);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task The_blocks_a_step_removed_read_back_and_stay_unowned()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.Claim(0, 0, 0, 5, ProvenancePass.Ground);
            written.AddStep(Stamps());
            written.AddStep(new BuildStep("carve cave", BuildStepKinds.Carve, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(0, 0)] = (2, 3) }).Sets())
                { Removed = new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(2, 3) } });
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps[1].Removed[(0, 0)]).IsEqualTo(CourseSet.Span(2, 3));
            await Assert.That(read.ClaimAt(0, 2, 0)).IsNull();
            await Assert.That(read.StackAt(0, 0).Single().Courses).IsEqualTo(CourseSet.Span(0, 1).Union(CourseSet.Span(4, 5)));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_from_before_the_owner_table_falls_back_to_null_instead_of_throwing()
    {
        // An earlier shape: a bare JSON array of runs, with no {owners, runs} wrapper at all. Deserializing
        // it as the current object shape fails to convert rather than returning null on its own, so TryRead has
        // to catch that itself — the file's own doc comment promises exactly this fallback.
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"),
                """[{"Z":0,"MinX":0,"MaxX":5,"structure":true}]""");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_missing_the_steps_field_falls_back_to_null_instead_of_throwing()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"), "{}");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_that_is_not_json_at_all_falls_back_to_null_instead_of_throwing()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"), "not json");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_owner_string_is_written_once_regardless_of_how_many_runs_repeat_it()
    {
        // A id-table encoding: the same owner claimed on two separate rows costs the string once, not once
        // per run — the sidecar's own size discipline.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.ClaimRect(0, 0, 2, 0, 0, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));
            written.ClaimRect(0, 5, 2, 5, 0, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));   // same owner, a distant row
            written.AddStep(Stamps());
            WorldProvenanceFile.Write(written, dir);

            var json = File.ReadAllText(Path.Combine(dir, "provenance.json"));
            // The unit is written once into the id table however many runs carry it, which is the whole
            // point of the table — two distant rows of one building cost one entry, not two.
            var occurrences = System.Text.RegularExpressions.Regex.Matches(json, "d-h1").Count;
            await Assert.That(occurrences).IsEqualTo(1);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_claim_reads_back_with_the_step_that_made_it_and_what_it_covered()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var spawn = new StampId("spawn", "red", 0);
            var road = new StampId(ThingKinds.Stroke, "lane", 0);
            written.ClaimRect(0, 0, 3, 0, 0, 5, ProvenancePass.Ground);
            written.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (Wide()).Sets()));
            written.ClaimRect(1, 0, 2, 0, 0, 5, ProvenancePass.Structure, spawn);
            written.AddStep(Stamps());
            written.Claim(2, 0, 0, 5, ProvenancePass.Prop, road);
            written.AddStep(new BuildStep("props", BuildStepKinds.Props, (Wide()).Sets()));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps[0].Claims.Count).IsEqualTo(4);
            await Assert.That(read.Steps[1].Claims[(1, 0)]).IsEqualTo(new ColumnClaim(ProvenancePass.Structure, spawn, CourseSet.Span(0, 5)));
            await Assert.That(read.Steps[2].Claims.Keys.ToList()).IsEquivalentTo(new[] { (2, 0) });
            await Assert.That(read.StackAt(2, 0).LastOrDefault().Owner).IsEqualTo(road);
            await Assert.That(read.StackAt(2, 0).Select(claim => claim.Owner).OfType<StampId>().ToList()).IsEquivalentTo(new[] { road });
            await Assert.That(read.Steps[1].Stacks[(2, 0)].Single().Owner).IsEqualTo(spawn);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_column_owned_by_several_things_stacked_reads_back_with_every_course()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var rock = new StampId(ThingKinds.Boulder, "rock", 0);
            var crown = new StampId(ThingKinds.Tree, "oak", 0);
            written.Claim([(4, 4)], new Dictionary<(int X, int Z), CourseSet> { [(4, 4)] = CourseSet.Span(30, 32) }, ProvenancePass.Prop, rock);
            written.Claim([(4, 4)], new Dictionary<(int X, int Z), CourseSet> { [(4, 4)] = CourseSet.Span(35, 36).With(38) }, ProvenancePass.Prop, crown);
            written.AddStep(new BuildStep("props", BuildStepKinds.Props, (Wide()).Sets()));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(4, 4).ToList()).IsEquivalentTo(new[]
            {
                new ColumnClaim(ProvenancePass.Prop, rock, CourseSet.Span(30, 32)),
                new ColumnClaim(ProvenancePass.Prop, crown, CourseSet.Span(35, 36).With(38)),
            }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(read.StackAt(4, 4).LastOrDefault().Owner).IsEqualTo(crown);
            await Assert.That(read.Placed([rock]).Single().Cells.ToList()).IsEquivalentTo(new[] { (4, 4) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_step_reads_back_in_order_with_its_courses()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>
            {
                [(0, 0)] = (0, 4), [(1, 0)] = (0, 4), [(2, 0)] = (0, 6),
            }).Sets()));
            written.AddStep(new BuildStep("rooms", BuildStepKinds.Room, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(1, 0)] = (5, 9) }).Sets()));
            written.AddStep(new BuildStep("enclose lane roof", BuildStepKinds.Enclosure, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(2, 0)] = (20, 20) }).Sets()) { Thing = "lane", Part = "roof" });
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps.Select(step => step.Stage).ToList())
                .IsEquivalentTo(new[] { "ground", "rooms", "enclose lane roof" });
            await Assert.That((read.Steps[2].Thing, read.Steps[2].Part)).IsEqualTo(("lane", "roof"));
            await Assert.That(read.Steps[0].Thing).IsNull();
            await Assert.That(read.Steps[0].Courses[(1, 0)]).IsEqualTo(CourseSet.Span(0, 4));
            await Assert.That(read.Steps[0].Courses[(2, 0)]).IsEqualTo(CourseSet.Span(0, 6));
            await Assert.That(read.Steps[1].Courses[(1, 0)]).IsEqualTo(CourseSet.Span(5, 9));
            await Assert.That(read.Steps[1].Courses.ContainsKey((0, 0))).IsFalse();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_step_reads_back_every_block_it_set_and_removed()
    {
        var dir = TempDir();
        try
        {
            var broken = CourseSet.Span(0, 2).Union(CourseSet.Span(5, 6)).With(9);
            var written = new WorldProvenance();
            written.AddStep(new BuildStep("shapes", BuildStepKinds.Shapes, new Dictionary<(int X, int Z), CourseSet>
            {
                [(0, 0)] = broken, [(1, 0)] = CourseSet.Span(0, 9),
            }));
            written.AddStep(new BuildStep("modifier dip", BuildStepKinds.Modifier, new Dictionary<(int X, int Z), CourseSet>
            {
                [(0, 0)] = CourseSet.Span(3, 4),
            }) { Removed = new Dictionary<(int X, int Z), CourseSet> { [(1, 0)] = CourseSet.Span(7, 9).With(4) } });
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps[0].Courses[(0, 0)]).IsEqualTo(broken);
            await Assert.That(read.Steps[0].Courses[(1, 0)]).IsEqualTo(CourseSet.Span(0, 9));
            await Assert.That(read.Steps[1].Courses[(0, 0)]).IsEqualTo(CourseSet.Span(3, 4));
            await Assert.That(read.Steps[1].Removed[(1, 0)]).IsEqualTo(CourseSet.Span(7, 9).With(4));
            await Assert.That(read.Steps[1].Columns.ToHashSet()).IsEquivalentTo(new[] { (0, 0), (1, 0) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_clip_reads_back_with_its_owner_block_and_what_stood_there()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var tree = new StampId("tree", "oak", 1);
            written.AddClip(new ProvenanceClip(tree, 4, 12, -3, 18, 1));
            written.AddClip(new ProvenanceClip(tree, 5, 12, -3, 17, 42));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Clips.ToList()).IsEquivalentTo(written.Clips.ToList());
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Paint_entries_read_back_per_layer_and_column_with_one_table_row_per_decision()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var meadow = new ProvenancePaint("meadow", null,
                [new PaintedCourses(0, 2, TerrainBucket.Bedrock, false), new PaintedCourses(3, 9, TerrainBucket.Fill, false),
                 new PaintedCourses(10, 11, TerrainBucket.Surface, false)]);
            var scree = new ProvenancePaint("meadow", "scree",
                [new PaintedCourses(0, 2, TerrainBucket.Bedrock, false), new PaintedCourses(3, 10, TerrainBucket.Fill, false),
                 new PaintedCourses(11, 11, TerrainBucket.Surface, true)]);
            for (var x = 0; x < 40; x++)
                for (var z = 0; z < 40; z++)
                    written.Paint("ground", x, z, x < 20 ? meadow : scree);
            written.Paint("deck", 5, 5, new ProvenancePaint("material:deck", null, [new PaintedCourses(20, 20, TerrainBucket.Rim, false)]));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.PaintAt("ground", 3, 7)).IsEqualTo(meadow);
            await Assert.That(read.PaintAt("ground", 33, 7)).IsEqualTo(scree);
            await Assert.That(read.PaintAt("deck", 5, 5)!.Surface).IsEqualTo(TerrainBucket.Rim);
            await Assert.That(read.PaintAt("deck", 5, 5)!.At(20)!.Value.Floor).IsEqualTo(20);
            await Assert.That(read.PaintAt("deck", 6, 5)).IsNull();
            await Assert.That(read.Painted["ground"].Count).IsEqualTo(1600);
            // A theme's name is written once per decision, not once per column.
            var text = File.ReadAllText(Path.Combine(dir, "provenance.json"));
            await Assert.That(text.Split("\"scree\"").Length - 1).IsEqualTo(1);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_route_reads_back_with_its_owner_line_ends_and_paved_courses_in_order()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var owner = new StampId(ThingKinds.Stroke, "lane", 1);
            written.AddRoute(new ProvenanceRoute(owner, true, [(0, 0), (1, 0), (2, 1)], [(0, 7, 0), (2, 8, 1), (1, 7, 0)]));
            WorldProvenanceFile.Write(written, dir);

            var route = WorldProvenanceFile.TryRead(dir)!.Routes.Single();
            await Assert.That(route.Owner).IsEqualTo(owner);
            await Assert.That(route.ClaimsGround).IsTrue();
            await Assert.That(route.From).IsEqualTo((0, 0));
            await Assert.That(route.To).IsEqualTo((2, 1));
            await Assert.That(route.Paved).IsEquivalentTo(new[] { (0, 7, 0), (2, 8, 1), (1, 7, 0) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static BuildStep Stamps() => new("structures", BuildStepKinds.Structures,
        Wide().Sets());

    private static Dictionary<(int X, int Z), (int Floor, int TopCourse)> Wide() =>
        Enumerable.Range(-20, 41).SelectMany(x => Enumerable.Range(-20, 41).Select(z => (x, z))).ToDictionary(cell => cell, _ => (0, 5));
}
