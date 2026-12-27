using System.Data;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.DataProvider.MySql;
using MySqlConnector;

namespace PgmStudio.Data.Schema;

/// <summary>The linq2db data connection over the MariaDB schema (MySqlConnector provider).</summary>
public sealed class PgmDb : DataConnection
{
    public PgmDb(DataOptions options) : base(options) { }

    /// <summary>The account a request writes as, set for each writing request. A library row the request creates is
    /// owned by it; outside a request, which is where the seed runs, it is null and the rows are nobody's.</summary>
    public string? Writer { get; set; }

    /// <summary>Stores a library row as made now, by <see cref="Writer"/> where it names nobody, and answers its id.</summary>
    public Task<long> InsertMadeAsync<TRow>(TRow row, CancellationToken ct = default) where TRow : class, ILibraryRow
    {
        row.CreatedAt = DateTime.UtcNow;
        row.OwnerUuid ??= Writer;
        return this.InsertWithInt64IdentityAsync(row, token: ct);
    }

    public ITable<MapRow> Maps => this.GetTable<MapRow>();
    public ITable<AuthorRow> Authors => this.GetTable<AuthorRow>();
    public ITable<StudioUserRow> StudioUsers => this.GetTable<StudioUserRow>();
    public ITable<StudioTokenRow> StudioTokens => this.GetTable<StudioTokenRow>();
    public ITable<RuleLevelRow> RuleLevels => this.GetTable<RuleLevelRow>();
    public ITable<MapNoteRow> MapNotes => this.GetTable<MapNoteRow>();
    public ITable<MapNoteMessageRow> MapNoteMessages => this.GetTable<MapNoteMessageRow>();
    public ITable<MapNoteReadRow> MapNoteReads => this.GetTable<MapNoteReadRow>();
    public ITable<ComposedBoardRow> ComposedBoards => this.GetTable<ComposedBoardRow>();
    public ITable<TeamRow> Teams => this.GetTable<TeamRow>();
    public ITable<KitRow> Kits => this.GetTable<KitRow>();
    public ITable<KitItemRow> KitItems => this.GetTable<KitItemRow>();
    public ITable<KitArmorRow> KitArmor => this.GetTable<KitArmorRow>();
    public ITable<RegionRow> Regions => this.GetTable<RegionRow>();
    public ITable<FilterRow> Filters => this.GetTable<FilterRow>();
    public ITable<WoolRow> Wools => this.GetTable<WoolRow>();
    public ITable<MonumentRow> Monuments => this.GetTable<MonumentRow>();
    public ITable<DestroyableRow> Destroyables => this.GetTable<DestroyableRow>();
    public ITable<CoreRow> Cores => this.GetTable<CoreRow>();
    public ITable<ControlPointRow> ControlPoints => this.GetTable<ControlPointRow>();
    public ITable<ScoreRow> Scores => this.GetTable<ScoreRow>();
    public ITable<FlagRow> Flags => this.GetTable<FlagRow>();
    public ITable<FlagPostRow> FlagPosts => this.GetTable<FlagPostRow>();
    public ITable<FlagNetRow> FlagNets => this.GetTable<FlagNetRow>();
    public ITable<PortalRow> Portals => this.GetTable<PortalRow>();
    public ITable<ScoreBoxRow> ScoreBoxes => this.GetTable<ScoreBoxRow>();
    public ITable<DamageRow> Damage => this.GetTable<DamageRow>();
    public ITable<MatchRulesRow> MatchRules => this.GetTable<MatchRulesRow>();
    public ITable<ShopRow> Shops => this.GetTable<ShopRow>();
    public ITable<ShopkeeperRow> Shopkeepers => this.GetTable<ShopkeeperRow>();
    public ITable<ModeRow> Modes => this.GetTable<ModeRow>();
    public ITable<SpawnRow> Spawns => this.GetTable<SpawnRow>();
    public ITable<MapSpawnerRow> MapSpawners => this.GetTable<MapSpawnerRow>();
    public ITable<RenewableRow> Renewables => this.GetTable<RenewableRow>();
    public ITable<BlockDropRuleRow> BlockDropRules => this.GetTable<BlockDropRuleRow>();
    public ITable<ApplyRuleRow> ApplyRules => this.GetTable<ApplyRuleRow>();
    public ITable<WoolBlockRow> WoolBlocks => this.GetTable<WoolBlockRow>();
    public ITable<ResourceBlockRow> ResourceBlocks => this.GetTable<ResourceBlockRow>();
    public ITable<ChestItemRow> ChestItems => this.GetTable<ChestItemRow>();
    public ITable<SpawnerBlockRow> SpawnerBlocks => this.GetTable<SpawnerBlockRow>();
    public ITable<MonumentCandidateRow> MonumentCandidates => this.GetTable<MonumentCandidateRow>();
    public ITable<CoreCandidateRow> CoreCandidates => this.GetTable<CoreCandidateRow>();
    public ITable<DestroyableCandidateRow> DestroyableCandidates => this.GetTable<DestroyableCandidateRow>();
    public ITable<FlagCandidateRow> FlagCandidates => this.GetTable<FlagCandidateRow>();
    public ITable<SegmentRow> Segments => this.GetTable<SegmentRow>();
    public ITable<FloorMarkRow> FloorMarks => this.GetTable<FloorMarkRow>();
    public ITable<DoorRunRow> DoorRuns => this.GetTable<DoorRunRow>();
    public ITable<LiftRunRow> LiftRuns => this.GetTable<LiftRunRow>();
    public ITable<MapArtifactRow> Artifacts => this.GetTable<MapArtifactRow>();
    public ITable<MapChangeRow> MapChanges => this.GetTable<MapChangeRow>();
    public ITable<MapChangeDocumentRow> MapChangeDocuments => this.GetTable<MapChangeDocumentRow>();
    public ITable<DocumentBlobRow> DocumentBlobs => this.GetTable<DocumentBlobRow>();
    public ITable<MapChangeSequenceRow> MapChangeSequences => this.GetTable<MapChangeSequenceRow>();
    public ITable<SymmetryRow> Symmetries => this.GetTable<SymmetryRow>();
    public ITable<MinecraftPlayerRow> MinecraftPlayers => this.GetTable<MinecraftPlayerRow>();
    public ITable<StyleRow> Styles => this.GetTable<StyleRow>();
    public ITable<ThemeRow> Themes => this.GetTable<ThemeRow>();
    public ITable<ThemeBucketRow> ThemeBuckets => this.GetTable<ThemeBucketRow>();
    public ITable<RoomStyleRow> RoomStyles => this.GetTable<RoomStyleRow>();
    public ITable<RoomStyleBandRow> RoomStyleBands => this.GetTable<RoomStyleBandRow>();
    public ITable<RoofStyleRow> RoofStyles => this.GetTable<RoofStyleRow>();
    public ITable<RoofStyleBandRow> RoofStyleBands => this.GetTable<RoofStyleBandRow>();
    public ITable<StoreyStyleRow> StoreyStyles => this.GetTable<StoreyStyleRow>();
    public ITable<StoreyStyleBandRow> StoreyStyleBands => this.GetTable<StoreyStyleBandRow>();
    public ITable<PorchStyleRow> PorchStyles => this.GetTable<PorchStyleRow>();
    public ITable<TreeStyleRow> TreeStyles => this.GetTable<TreeStyleRow>();
    public ITable<BoulderStyleRow> BoulderStyles => this.GetTable<BoulderStyleRow>();
    public ITable<ChestLoadoutRow> ChestLoadouts => this.GetTable<ChestLoadoutRow>();
    public ITable<BiomePatternRow> BiomePatterns => this.GetTable<BiomePatternRow>();
    public ITable<RoomStyleStoreyRow> RoomStyleStoreys => this.GetTable<RoomStyleStoreyRow>();

    /// <summary>
    /// Run <paramref name="write"/> as one unit: either everything it writes lands or none of it does.
    ///
    /// <para>The studio replaces rather than patches — a document, a map's features and an artifact are each
    /// stored by deleting what is there and writing what was posted — so a fault between the two halves
    /// leaves a map with its old state gone and its new state half written, which no read can tell from a
    /// map that was authored that way.</para>
    ///
    /// <para><b>Nesting joins rather than fails.</b> A connection carries one transaction and
    /// <see cref="DataConnection.BeginTransactionAsync"/> throws on a second, but one writer legitimately
    /// calls another over the same connection — a finished sketch writes its feature rows and its artifacts
    /// through two of them — so the outermost call owns the boundary and an inner one runs inside it.</para>
    ///
    /// <para>A write the database ends with a deadlock is run again, three times at most, so <paramref name="write"/>
    /// must be safe to run again after a rollback. An inner one is never run again: the outermost call is.</para>
    /// </summary>
    public async Task InOneWriteAsync(Func<Task> write, CancellationToken ct = default)
    {
        if (Transaction is not null) { await write(); return; }
        await RunAgainOnDeadlockAsync(async () =>
        {
            await using var tx = await BeginTransactionAsync(ct);
            await write();
            await tx.CommitAsync(ct);
            return true;
        }, ct);
    }

    /// <inheritdoc cref="InOneWriteAsync(Func{Task}, CancellationToken)"/>
    /// <remarks>For a write that answers something — the id a row was inserted under, or whether the row it
    /// meant to replace was there at all. The answer is produced inside the boundary and handed back after
    /// it closes, so a caller reads it without holding the transaction open to do so.</remarks>
    public async Task<T> InOneWriteAsync<T>(Func<Task<T>> write, CancellationToken ct = default)
    {
        if (Transaction is not null) return await write();
        return await RunAgainOnDeadlockAsync(async () =>
        {
            await using var tx = await BeginTransactionAsync(ct);
            var answered = await write();
            await tx.CommitAsync(ct);
            return answered;
        }, ct);
    }

    /// <summary>One write at read committed, kept where <paramref name="keeps"/> accepts the answer; never nested.</summary>
    public async Task<T> InOneWriteAsync<T>(Func<Task<T>> write, Func<T, bool> keeps, CancellationToken ct = default)
    {
        if (Transaction is not null)
            throw new InvalidOperationException("a write that may be rolled back cannot run inside another write");
        return await RunAgainOnDeadlockAsync(async () =>
        {
            await using var tx = await BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var answered = await write();
            if (keeps(answered)) await tx.CommitAsync(ct);
            return answered;
        }, ct);
    }

    private const int Tries = 3, ShortestPauseMs = 50, LongestPauseMs = 400;

    private static async Task<T> RunAgainOnDeadlockAsync<T>(Func<Task<T>> attempt, CancellationToken ct)
    {
        for (var tried = 1; ; tried++)
        {
            try { return await attempt(); }
            catch (MySqlException fault) when (fault.ErrorCode == MySqlErrorCode.LockDeadlock && tried < Tries)
            {
                await Task.Delay(Random.Shared.Next(ShortestPauseMs, LongestPauseMs + 1), ct);
            }
        }
    }
}

/// <summary>Builds linq2db <see cref="DataOptions"/> for the MariaDB/MySqlConnector provider.</summary>
public static class PgmDataOptions
{
    public static DataOptions ForConnectionString(string connectionString) =>
        new DataOptions().UseMySql(connectionString, MySqlVersion.MariaDB10, MySqlProvider.MySqlConnector, o => o);
}
