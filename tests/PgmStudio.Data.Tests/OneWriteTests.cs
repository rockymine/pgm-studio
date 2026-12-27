using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using MySqlConnector;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;

namespace PgmStudio.Data.Tests;

/// <summary>
/// A write that replaces lands whole or not at all.
///
/// <para>The studio stores by replacing — a document, a map's features and an artifact are each written by
/// dropping what is there and inserting what was posted — so the window between the two halves is a state no
/// author ever authored, and no read can tell it apart from a map that really does have less in it. What is
/// asserted here is that the window does not exist.</para>
///
/// <para>The second test is the one the shape turns on. A connection carries a single transaction, so a
/// writer that opens one and calls another writer that opens one is a runtime fault, not merely a wasted
/// nesting — and a finished sketch does exactly that, writing its segment rows and its three artifacts
/// through two writers over one connection. The inner call joins the outer boundary instead, which means an
/// inner write is undone by an outer failure.</para>
/// </summary>
[NotInParallel]
public sealed class OneWriteTests
{
    private static readonly byte[] Before = "before"u8.ToArray();
    private static readonly byte[] After = "after"u8.ToArray();

    [Test]
    public async Task A_fault_part_way_through_leaves_what_was_there()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var artifacts = new MapArtifactStore(db);
        var mapId = await InsertMapAsync(db);
        await artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, Before);

        await Assert.That(async () => await db.InOneWriteAsync(async () =>
        {
            await artifacts.DeleteAsync(mapId, ArtifactKind.MapViewsJson);
            throw new InvalidOperationException("the write did not finish");
        })).Throws<InvalidOperationException>();

        await Assert.That(await artifacts.LoadAsync(mapId, ArtifactKind.MapViewsJson)).IsEquivalentTo(Before)
            .Because("the delete was half of a replacement that never completed");
    }

    /// <summary>A write inside a write is one write: the inner one's completion is not a commit, so the
    /// outer failure takes its rows with it.</summary>
    [Test]
    public async Task A_write_inside_a_write_is_undone_by_the_outer_failure()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var artifacts = new MapArtifactStore(db);
        var mapId = await InsertMapAsync(db);

        await Assert.That(async () => await db.InOneWriteAsync(async () =>
        {
            // Opens its own write, which joins this one rather than failing on a second transaction.
            await artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, After);
            throw new InvalidOperationException("the write did not finish");
        })).Throws<InvalidOperationException>();

        await Assert.That(await artifacts.LoadAsync(mapId, ArtifactKind.MapViewsJson)).IsNull();
    }

    /// <summary>And the ordinary path still commits. Asserted because a wrapper that rolled everything back
    /// would satisfy both tests above and store nothing at all.</summary>
    [Test]
    public async Task A_write_that_finishes_is_kept()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var artifacts = new MapArtifactStore(db);
        var mapId = await InsertMapAsync(db);
        await artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, Before);

        await db.InOneWriteAsync(() => artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, After));

        await Assert.That(await artifacts.LoadAsync(mapId, ArtifactKind.MapViewsJson)).IsEquivalentTo(After);
    }

    /// <summary>A write that answers a refusal is rolled back, however far it got.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_write_whose_answer_is_not_kept_leaves_what_was_there(bool kept)
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var artifacts = new MapArtifactStore(db);
        var mapId = await InsertMapAsync(db);
        await artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, Before);

        var answered = await db.InOneWriteAsync(async () =>
        {
            await artifacts.SaveAsync(mapId, ArtifactKind.MapViewsJson, After);
            return "answered";
        }, keeps: _ => kept);

        await Assert.That(answered).IsEqualTo("answered");
        await Assert.That(await artifacts.LoadAsync(mapId, ArtifactKind.MapViewsJson))
            .IsEquivalentTo(kept ? After : Before);
    }

    /// <summary>Two writes that lock two rows in opposite order both end: the database ends one with a deadlock,
    /// and it runs again.</summary>
    [Test]
    public async Task Two_writes_that_deadlock_both_end()
    {
        await TestDb.ResetSchemaAsync();
        await using var first = TestDb.Connect();
        await using var second = TestDb.Connect();
        var one = await InsertMapAsync(first, "deadlock-one");
        var two = await InsertMapAsync(first, "deadlock-two");
        var firstLocked = new TaskCompletionSource();
        var secondLocked = new TaskCompletionSource();

        Task Write(PgmDb db, long held, long wanted, string name, TaskCompletionSource mine, TaskCompletionSource other) =>
            db.InOneWriteAsync(async () =>
            {
                await db.Maps.Where(map => map.Id == held).Set(map => map.Name, name).UpdateAsync();
                mine.TrySetResult();
                await other.Task;
                await db.Maps.Where(map => map.Id == wanted).Set(map => map.Name, name).UpdateAsync();
            });

        await Task.WhenAll(
            Write(first, one, two, "first", firstLocked, secondLocked),
            Write(second, two, one, "second", secondLocked, firstLocked)).WaitAsync(TimeSpan.FromSeconds(30));

        var names = await first.Maps.Select(map => map.Name).ToListAsync();
        await Assert.That(names.Distinct().Count()).IsEqualTo(1).Because("the later write renamed both");
    }

    /// <summary>A write that deadlocks every time ends after three tries, and a write inside another is not run
    /// again on its own.</summary>
    [Test]
    public async Task A_deadlock_is_tried_three_times_by_the_outermost_write()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        int outer = 0, inner = 0;

        await Assert.That(async () => await db.InOneWriteAsync(async () =>
        {
            outer++;
            await db.InOneWriteAsync(async () =>
            {
                inner++;
                await db.ExecuteAsync("SIGNAL SQLSTATE '40001' SET MYSQL_ERRNO = 1213, MESSAGE_TEXT = 'deadlock'");
            });
        })).Throws<MySqlException>();

        await Assert.That(outer).IsEqualTo(3);
        await Assert.That(inner).IsEqualTo(3);
    }

    private static Task<long> InsertMapAsync(PgmDb db, string slug = "one-write") =>
        db.InsertWithInt64IdentityAsync(new MapRow
        {
            Slug = slug, Name = "one write", Gamemode = "ctw", Progress = MapProgress.Sketch,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
        });
}
