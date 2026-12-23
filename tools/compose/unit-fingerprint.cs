#:project ../../src/PgmStudio.Build/PgmStudio.Build.csproj
// team-unit fingerprint: a total hash of allocate->fill over every symmetry x preset x seed. Serializes
// EVERYTHING the allocator decides (box rects, hub form, flip, per-wool fill, every joint with the hub, the
// spawn facing) and everything the filler emits (piece id, rect, role, part, owning box), then hashes it —
// per preset and overall. The check a refactor runs against: a pure structure pass must leave the total
// bit-identical, and a behavioural change should move exactly the presets it claims to.
// Run: dotnet run tools/compose/unit-fingerprint.cs
// NB `dotnet run <script>.cs` caches its build keyed on the SCRIPT — after changing src/, first
//    rm -rf ~/.local/share/dotnet/runfile/unit-fingerprint-*   or it silently re-reports the old hash.
using System.Security.Cryptography;
using System.Text;
using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Geom;

// one preset per size band, plus a second count inside the wide ones — the envelope is derived the way a
// compose derives it, so the land and the corridor are the band's rather than a number picked here
var presets = new (string Label, int Players)[]
{
    ("nano", 8), ("nano+", 12), ("micro", 16), ("micro+", 20),
    ("milli", 24), ("centi", 32), ("centi+", 40),
};
var symmetries = new[] { FoldMode.MirrorZ, FoldMode.MirrorX, FoldMode.Rot180 };
const int seeds = 400;

var all = new StringBuilder();
foreach (var sym in symmetries)
foreach (var (label, players) in presets)
{
    var env = Envelope.Derive(new ComposeRequest(players, 2, sym), new ComposeRng(0));
    var sb = new StringBuilder();
    int alloc = 0, filled = 0;

    for (var seed = 0; seed < seeds; seed++)
    {
        sb.Append($"[{sym.Word()}/{label}/{seed}]");
        if (TeamUnitAllocator.Allocate(env, new ComposeRng((ulong)seed)) is not { } a) { sb.Append("NOALLOC\n"); continue; }
        alloc++;
        foreach (var b in a)
            sb.Append($"B({b.Id},{b.Role},[{string.Join(" ", b.Rect)}],lane={b.LaneWidth}," +
                $"form={b.Hub?.Form.ToString() ?? "-"},flip={b.Hub?.FlipV ?? false}," +
                $"wool={(b.Wool is null ? "-" : $"{b.Wool.Family}:{b.Wool.Placement}:{b.Wool.Flip}:{b.Wool.WoolAtEnd}")});");
        foreach (var j in RectLayout.Read([.. a.Select(b => b.Rect)]).JointsOf(0))
            sb.Append($"J({a[j.A].Id}->{a[j.B].Id},{j.Shared.Side}@{j.Shared.Span.Min}+{j.Shared.Span.Length});");

        if (TeamUnitFiller.Fill(a, env.Cell, new ComposeRng((ulong)seed)) is not { } f)
        { sb.Append("NOFILL\n"); continue; }
        filled++;
        foreach (var p in f.Rects)
            sb.Append($"P({p.Id},[{string.Join(" ", p.Rect)}],{p.Role},{p.Part},{p.Box.Id}/{p.Box.Role});");
        sb.Append($"spawn({f.Spawn.RectId},[{f.Spawn.X} {f.Spawn.Z}],{f.SpawnFacing});");
        foreach (var wl in f.Wools) sb.Append($"wool({wl.RectId},[{wl.X} {wl.Z}]);");
        sb.Append('\n');
    }

    var text = sb.ToString();
    all.Append(text);
    Console.WriteLine($"{sym.Word(),-9} {label,-6} alloc {alloc,3}/{seeds}  filled {filled,3}  {Hash(text)}");
}

Console.WriteLine($"\nTOTAL {Hash(all.ToString())}   ({all.Length} chars)");

static string Hash(string s) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..16];
