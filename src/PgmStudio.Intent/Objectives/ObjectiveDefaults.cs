using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>The defaults of a generated destroyable or core, shared by the plan compiler and the stamper.</summary>
public static class ObjectiveDefaults
{
    // ── destroyable (DTM) ──────────────────────────────────────────────────────────────────────────────

    /// <summary>The 1×3×1 pillar — tall enough to read as a monument, small enough to break in a raid.</summary>
    public const DestroyableStyle Style = DestroyableStyle.Pillar3;

    /// <summary>Over half the corpus, and the right structure for a goal: opaque, blast-resistant, unmistakable.</summary>
    public const string Materials = "obsidian";

    /// <summary>Blocks of air under a destroyable (DT3).</summary>
    public const int DestroyableOver = 4;

    /// <summary>Whether a goal the studio authors lets its team put a broken block back.</summary>
    public const bool Repairable = false;

    // ── the mode ladder (DTM + DTC) ─────────────────────────────────────────────────────────────────────
    // What every objective is made of at the start is what makes it a goal — obsidian, opaque and slow. What
    // makes a match END is that it stops being obsidian. PGM's <modes> swap an objective's material at a
    // stated time, and the corpus is near-unanimous that a destroy map needs them: of the 314 DTM/DTC maps
    // in CommunityMaps + PublicMaps, 173 declare <modes>, and 171 of those have an objective opted in.
    //
    // The ladder below is the corpus's modal answer. Of the maps whose first mode is the commonest pair,
    // gold block at 15m (63 of 118 gold-block firsts), the commonest second is glass at 20m (18 of 57).

    /// <summary>The material an objective becomes first, and when. Gold block is the corpus's answer by a
    /// wide margin — soft enough to break in a raid, still obviously a monument.</summary>
    public const string FirstMode = "gold block";
    public const string FirstModeAfter = "15m";

    /// <summary>And what it becomes after that: glass, which ends a match rather than prolonging it.</summary>
    public const string SecondMode = "glass";
    public const string SecondModeAfter = "20m";

    // ── control point (CP/KotH) ────────────────────────────────────────────────────────────────────────

    /// <summary>The pad's side, in blocks. The corpus capture footprint is 7 × 7 at the median, and the
    /// footprint a capture region covers is the pad's own in more than half of it, so one number answers
    /// both.</summary>
    public const int ControlPointSize = 7;

    /// <summary>The closed range a pad's side may take. Below 3 there is no pad to read the pie on; above 15
    /// a point stops being a place and becomes an area, and the corpus's widest square pad is 19.</summary>
    public const int MinControlPointSize = 3;
    public const int MaxControlPointSize = 15;

    /// <summary>The most points a second one control point may pay.</summary>
    public const int MaxControlPointPoints = 100;

    /// <summary>The longest a control point may take to capture, in seconds.</summary>
    public const int MaxCaptureSeconds = 600;

    /// <summary>The most air a destroyable may stand over.</summary>
    public const int MaxGoalHeight = 64;

    /// <summary>How many blocks of the air over the pad count as standing on it. Three is the corpus median,
    /// and it is what makes the point capturable at all: a player on the pad occupies the block one above
    /// it, so a volume that does not reach there is a hill nobody can take.</summary>
    public const int ControlPointCaptureHeight = 3;

    /// <summary>What a point pays its owner per second, and how long a team must hold it to take it. The
    /// corpus is emphatic on both — 151 of 316 points score 1, and 193 of 316 capture in 5 seconds.</summary>
    public const double ControlPointPoints = 1;
    public const int ControlPointCaptureSeconds = 5;
    public static readonly string ControlPointCaptureTime = $"{ControlPointCaptureSeconds}s";

    /// <summary>How long a touch point takes to change hands: the shortest a capture can be, so a step onto it
    /// is enough.</summary>
    public const string TouchCaptureTime = "0.1s";

    /// <summary>How long a team holds every hill to reach the score limit of a map that states none, in seconds.</summary>
    public const int ControlPointHoldSeconds = 250;

    /// <summary>The shortest a match held on every hill lasts without complaint, in seconds.</summary>
    public const int ShortestControlPointHoldSeconds = 120;

    /// <summary>What holding a King of the Flag flag pays, per second (author; 47 of 55 corpus flags).</summary>
    public const double FlagPointsRate = 1;

    /// <summary>The hearts a lowered flag carrier keeps — 12 health, the corpus's commonest King of the Flag
    /// carrier (health boost −3 on 6 maps).</summary>
    public const int FlagCarrierHearts = 6;

    /// <summary>The score a King of the Flag match ends at where the author states none: the corpus's commonest
    /// limit (200, on 5 of 10 maps stating one).</summary>
    public const int FlagScoreLimit = 200;

    /// <summary>The score a Capture the Flag match ends at where the author states none: the corpus's commonest
    /// limit (3, on 15 of the 30 CTF maps stating one), each capture paying one.</summary>
    public const int CtfScoreLimit = 3;

    /// <summary>What a kill pays on a team deathmatch board (147 of the 167 corpus maps scoring kills).</summary>
    public const int KillPoints = 1;

    /// <summary>How long a match runs that states no time limit and that nothing else ends.</summary>
    public const string TimeLimit = "8m";

    /// <summary>How many entries into a score box end a match played for score boxes alone.</summary>
    public const int ScoreBoxEntriesToWin = 7;

    /// <summary>What capturing a flag in a net pays (122 of 140 corpus nets).</summary>
    public const int FlagNetPoints = 1;

    /// <summary>How long a dropped team's flag lies before it goes home on its own: the corpus's commonest stated
    /// recover time (42 of 166 owned flags).</summary>
    public const string FlagRecoverTime = "15s";

    /// <summary>How far a team's net reaches either side of its flag's post, in blocks: a 5×3×5 box, the corpus's
    /// common net round a post (cylinders of radius 2 and 3, cuboids of 5×3×5).</summary>
    public const int FlagNetReach = 2;

    /// <summary>How many blocks tall a team's net is, from the block its flag stands in.</summary>
    public const int FlagNetHeight = 3;

    /// <summary>What entering a score box pays (122 of 209 corpus boxes).</summary>
    public const int ScoreBoxPoints = 1;

    /// <summary>The colour a pad is laid in, and therefore the colour it returns to whenever the point goes
    /// neutral — PGM restores the blocks it found rather than choosing one. White is what 263 of 359 corpus
    /// pads are, and it is the only neutral that reads as neutral against sixteen team dyes.</summary>
    public const string ControlPointColor = "white";

    // ── core (DTC) ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The lava's own footprint, in blocks — <b>what an author states</b>, and one of the three
    /// knobs a core has. 3 leaves the 5×5×5 obsidian casing that dominates the corpus (DC1).</summary>
    public const int CoreLava = 3;

    /// <summary>How many courses of lava stand inside the casing. The second knob.</summary>
    public const int CoreLavaHeight = 3;

    /// <summary>The closed range each of the two takes. A core is chosen from presets rather than designed:
    /// stating the <em>interior</em> and bounding it is what makes an impossible casing unstatable, where
    /// independent size and shell knobs let one be typed and refused a phase later.</summary>
    public const int MinCoreLava = 2, MaxCoreLava = 5;
    public const int MinCoreLavaHeight = 2, MaxCoreLavaHeight = 5;

    /// <summary>Casing thickness. Not a knob: 1 block in 65% of corpus cores, and the wall a lava footprint
    /// is measured inside — the author states the lava and the casing follows from it.</summary>
    public const int CoreShell = 1;

    /// <summary>The casing a stated interior implies: its width and depth are the lava's footprint walled on
    /// both sides, and its height the lava's courses plus the floor, plus the cap where there is one. An open
    /// top is a course of casing the author gave up, so the same lava height reads one block shorter.</summary>
    public static (int Size, int Height) CoreCasing(int lava, int lavaHeight, bool openTop) =>
        (lava + 2 * CoreShell, lavaHeight + (openTop ? CoreShell : 2 * CoreShell));

    /// <summary>Blocks of air under the casing (DC2).</summary>
    public const int CoreOver = 6;

    /// <summary>How far lava must fall below the casing to leak (DC2).</summary>
    public const int CoreLeak = 5;

    /// <summary>The height past which a goal is complained about, in blocks.</summary>
    public const int MaxOver = 12;

    /// <summary>Blocks to dig under a core before its lava can leak (DC2).</summary>
    public static int DigDepth(int leak, int over) => Math.Max(0, leak + 1 - over);
}
