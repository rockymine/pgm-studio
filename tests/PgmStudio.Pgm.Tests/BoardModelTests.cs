using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// The plan wire model: parse round-trips, defaults (<c>mirrors</c> true, absent optional fields), and that
/// the checked-in seed plans deserialise into the expected shape.
/// </summary>
public sealed class BoardModelTests
{
    [Test]
    public async Task Parses_a_plan_and_round_trips_through_json()
    {
        const string json = """
        {
          "plan": 2,
          "meta": { "name": "T" },
          "globals": { "cell": 5, "symmetry": "rot_180", "maxPlayers": 12, "surface": 9, "headroom": 11 },
          "pieces": [ { "id": "a", "role": "lane", "rect": [1, 5, 2, 6] },
                      { "id": "b", "role": "mid", "rect": [1, 1, 2, 2], "surface": 13, "mirrors": false } ],
          "zones": [ { "id": "z", "rect": [-3, -5, 6, 10], "holes": [ [-1, -1, 2, 2] ] } ],
          "placements": {
            "spawns": [ { "piece": "a", "at": [5, 25], "facing": "front" } ],
            "wools":  [ { "piece": "a", "at": [5, 40], "color": "orange" } ],
            "iron":   [ { "piece": "a", "at": [0, 20] } ]
          }
        }
        """;
        var plan = BoardModel.Parse(json)!;
        await Assert.That(plan.Globals.Cell).IsEqualTo(5);
        await Assert.That(plan.Pieces.Count).IsEqualTo(2);
        await Assert.That(plan.Pieces[0].MirrorsOrDefault).IsTrue();     // absent → default true
        await Assert.That(plan.Pieces[1].MirrorsOrDefault).IsFalse();    // explicit false
        await Assert.That(plan.Pieces[1].Surface).IsEqualTo(13);
        await Assert.That(plan.Zones[0].Holes.Count).IsEqualTo(1);
        await Assert.That(plan.Placements.Wools[0].Color).IsEqualTo("orange");
        await Assert.That(plan.Placements.Iron.Count).IsEqualTo(1);

        var reparsed = BoardModel.Parse(plan.ToJson())!;
        await Assert.That(reparsed.Pieces.Count).IsEqualTo(2);
        await Assert.That(reparsed.Placements.Spawns[0].Facing).IsEqualTo("front");
    }

    [Test]
    public async Task Legacy_piece_roles_map_to_piece_and_intent_roles_survive()
    {
        var plan = BoardModel.Parse("""
        { "plan":2,
          "pieces":[ {"id":"a","role":"lane","rect":[0,0,2,2]},
                     {"id":"b","role":"hub","rect":[2,0,2,2]},
                     {"id":"c","role":"mid","rect":[4,0,2,2]},
                     {"id":"d","role":"wool-room","rect":[6,0,2,2]},
                     {"id":"e","role":"spawn","rect":[8,0,2,2]},
                     {"id":"f","rect":[10,0,2,2]} ] }
        """)!;
        await Assert.That(plan.Pieces[0].Role).IsEqualTo(PieceRoles.Piece);   // lane
        await Assert.That(plan.Pieces[1].Role).IsEqualTo(PieceRoles.Piece);   // hub
        await Assert.That(plan.Pieces[2].Role).IsEqualTo(PieceRoles.Piece);   // mid
        await Assert.That(plan.Pieces[3].Role).IsEqualTo(PieceRoles.WoolRoom);
        await Assert.That(plan.Pieces[4].Role).IsEqualTo(PieceRoles.Spawn);
        await Assert.That(plan.Pieces[5].Role).IsEqualTo(PieceRoles.Piece);   // absent → default
    }

    [Test]
    public async Task Buffer_role_round_trips_and_is_an_annotation()
    {
        // Canonical preserves the buffer annotation role (Normalize must not fold it to piece); an unknown role
        // still folds to piece.
        var plan = BoardModel.Parse("""
        { "plan":2,
          "pieces":[ {"id":"buffer","role":"buffer","rect":[0,0,2,2]},
                     {"id":"x","role":"nonsense","rect":[2,0,2,2]} ] }
        """)!;
        await Assert.That(plan.Pieces[0].Role).IsEqualTo(PieceRoles.Buffer);   // survives Normalize
        await Assert.That(plan.Pieces[1].Role).IsEqualTo(PieceRoles.Piece);    // unknown → piece

        var reparsed = BoardModel.Parse(plan.ToJson())!;
        await Assert.That(reparsed.Pieces[0].Role).IsEqualTo(PieceRoles.Buffer);

        await Assert.That(PieceRoles.Canonical("buffer")).IsEqualTo(PieceRoles.Buffer);
        await Assert.That(PieceRoles.IsAnnotation(PieceRoles.Buffer)).IsTrue();
        await Assert.That(PieceRoles.IsGenerating(PieceRoles.Buffer)).IsFalse();
        await Assert.That(PieceRoles.IsAnnotation(PieceRoles.Piece)).IsFalse();
        await Assert.That(PieceRoles.IsGenerating(PieceRoles.Piece)).IsTrue();
    }

    [Test]
    public async Task Walls_parse_and_round_trip()
    {
        var plan = BoardModel.Parse("""
        { "plan":2,
          "pieces":[ {"id":"a","role":"piece","rect":[0,0,2,2]}, {"id":"b","role":"piece","rect":[2,0,2,2]} ],
          "walls":[ {"a":"a","b":"b"} ] }
        """)!;
        await Assert.That(plan.Walls.Count).IsEqualTo(1);
        await Assert.That(plan.Walls[0].A).IsEqualTo("a");
        await Assert.That(plan.Walls[0].B).IsEqualTo("b");

        var reparsed = BoardModel.Parse(plan.ToJson())!;
        await Assert.That(reparsed.Walls.Count).IsEqualTo(1);
        await Assert.That(reparsed.Walls[0].B).IsEqualTo("b");
    }

    [Test]
    public async Task Absent_optional_color_is_null_and_defaults_apply()
    {
        var plan = BoardModel.Parse("""{ "plan": 2, "placements": { "wools": [ { "piece": "a", "at": [0, 0] } ] } }""")!;
        await Assert.That(plan.Placements.Wools[0].Color).IsNull();
        await Assert.That(plan.Globals.Cell).IsEqualTo(4);              // default cell
        await Assert.That(plan.Globals.Symmetry).IsEqualTo("rot_180");
    }

    [Test]
    public async Task Each_seed_plan_parses()
    {
        foreach (var name in new[] { "base-2island", "base-2wool", "base-4team" })
        {
            var plan = BoardModel.Parse(BoardTestSupport.ReadSeed($"{name}.plan.json"))!;
            await Assert.That(plan.Pieces.Count).IsGreaterThan(0);
            await Assert.That(plan.Placements.Spawns.Count).IsGreaterThan(0);
        }
    }

    /// <summary>A plan serializes to the same bytes on every machine that writes one.
    ///
    /// <para>Indented JSON takes its line ending from <see cref="Environment.NewLine"/> unless told otherwise,
    /// so without a pinned one the same plan is CRLF on Windows and LF elsewhere. That is not cosmetic: a plan
    /// is stored as an artifact and digested by <c>ComposerFingerprint</c>, so a host-dependent byte makes one
    /// plan two documents — and made every composer fingerprint on a Windows checkout disagree with a record
    /// taken on Linux, which reads as the composer's geometry having moved when nothing had.</para></summary>
    [Test]
    public async Task A_plan_writes_the_same_line_ending_everywhere()
    {
        var plan = BoardModel.Parse(BoardTestSupport.ReadSeed("base-2wool.plan.json"))!;
        var json = plan.ToJson();

        await Assert.That(json).Contains("\n")
            .Because("the plan is written indented, so it has line endings");
        await Assert.That(json).DoesNotContain("\r")
            .Because("a plan's bytes may not depend on the host that wrote them");
    }

    /// <summary>A document that parses as JSON but states a list as null, a marker with the wrong number of
    /// coordinates or two pieces under one id is refused by the reader with the field named, rather than
    /// reaching the contact graph and failing there.</summary>
    [Test]
    [Arguments("{\"plan\":2,\"pieces\":null}", "pieces")]
    [Arguments("{\"plan\":2,\"placements\":{\"spawns\":null}}", "placements.spawns")]
    [Arguments("{\"plan\":2,\"pieces\":[{\"id\":\"a\",\"rect\":[0,0,2,2]}],\"placements\":{\"spawns\":[{\"piece\":\"a\",\"at\":[1]}]}}", "placements.spawns[0].at")]
    [Arguments("{\"plan\":2,\"pieces\":[{\"id\":\"a\",\"rect\":[0,0,2,2]},{\"id\":\"a\",\"rect\":[4,0,2,2]}]}", "pieces[1].id")]
    public async Task A_shape_the_reader_cannot_hold_is_refused_by_field(string json, string field)
    {
        await Assert.That(BoardModel.Stated(json)).IsNull();
        var fault = BoardModel.Unreadable(json);
        await Assert.That(fault).IsTypeOf<PgmStudio.Domain.DocumentFault>();
        await Assert.That(((PgmStudio.Domain.DocumentFault)fault).Field).IsEqualTo(field);
    }
}
