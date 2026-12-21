using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Data.Tests;

/// <summary>Repository helpers beyond the entity-graph round-trip — slug uniquification for URL imports
/// (a download URL carries the world's own name, so independent imports collide on the base slug).</summary>
[NotInParallel]
public sealed class MapRepositoryTests
{
    [Test]
    public async Task UniqueSlugAsync_suffixes_past_taken_slugs()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var repo = new MapRepository(db);

        // a free base slug comes back unchanged
        await Assert.That(await repo.UniqueSlugAsync("rockymine")).IsEqualTo("rockymine");

        await Insert(repo, "rockymine");
        await Assert.That(await repo.UniqueSlugAsync("rockymine")).IsEqualTo("rockymine-2");

        await Insert(repo, "rockymine-2");
        await Assert.That(await repo.UniqueSlugAsync("rockymine")).IsEqualTo("rockymine-3");

        // the "taken" check is case-insensitive, so a differently-cased base still gets suffixed
        await Assert.That(await repo.UniqueSlugAsync("RockyMine")).IsEqualTo("RockyMine-3");
    }

    /// <summary>The Edit progress lists by slug and every other progress by recency. An edit row's
    /// <c>updated_at</c> records when the ingest pipeline last wrote it rather than when its author last
    /// worked on it — a re-processing pass stamps whole batches within a second of each other — so recency
    /// there orders the list by something that carries no authoring signal and renders as runs of
    /// alphabetical batches.</summary>
    [Test]
    public async Task The_edit_progress_lists_by_slug_and_the_others_by_recency()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var repo = new MapRepository(db);

        // Three rows per progress, inserted so that slug order and recency order disagree.
        var batch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var progress in new[] { MapProgress.Edit, MapProgress.Sketch })
        {
            await At(repo, $"{progress}-charlie", progress, batch.AddMinutes(3));
            await At(repo, $"{progress}-alpha", progress, batch.AddMinutes(2));
            await At(repo, $"{progress}-bravo", progress, batch.AddMinutes(1));
        }

        var edit = (await repo.ListByProgressAsync(MapProgress.Edit)).Select(row => row.Slug).ToList();
        await Assert.That(string.Join(" ", edit)).IsEqualTo("edit-alpha edit-bravo edit-charlie");

        var sketch = (await repo.ListByProgressAsync(MapProgress.Sketch)).Select(row => row.Slug).ToList();
        await Assert.That(string.Join(" ", sketch)).IsEqualTo("sketch-charlie sketch-alpha sketch-bravo");
    }

    /// <summary>A sketch map's goals have no box until its world is built, so it holds no destroyable or core
    /// row; the goals its intent states are what make it DTM and DTC in the list.</summary>
    [Test]
    public async Task The_goals_an_intent_states_count_before_the_world_is_built()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var repo = new MapRepository(db);
        var stated = await Insert(repo, "stated");
        var bare = await Insert(repo, "bare");

        await new MapArtifactStore(db).SaveJsonAsync(stated, ArtifactKind.MapIntentJson, new MapIntent
        {
            Destroyables = [new DestroyableIntent { Owner = "red", Name = "Red Monument" }],
            Cores = [new CoreIntent { Owner = "blue" }],
        });
        await new MapArtifactStore(db).SaveJsonAsync(bare, ArtifactKind.MapIntentJson, new MapIntent());

        var modes = await repo.GamemodesAsync();
        await Assert.That(modes[stated]).IsEquivalentTo(new[] { "dtm", "dtc" });
        await Assert.That(modes.ContainsKey(bare)).IsFalse();
    }

    private static Task<long> Insert(MapRepository repo, string slug) => repo.InsertAsync(new MapRow
    {
        Slug = slug, Name = slug, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
    });

    private static Task<long> At(MapRepository repo, string slug, string progress, DateTime updated) =>
        repo.InsertAsync(new MapRow
        {
            Slug = slug, Name = slug, Progress = progress, CreatedAt = updated, UpdatedAt = updated,
        });
}
