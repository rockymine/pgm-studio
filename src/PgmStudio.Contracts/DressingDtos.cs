namespace PgmStudio.Contracts;

/// <summary>What a prop's preview patch placed.</summary>
/// <param name="Plants">Grass, ferns and flowers on the patch.</param>
/// <param name="Boulders">Rocks on the patch, each counted once.</param>
/// <param name="Trees">Trees on the patch, counted by trunk.</param>
/// <param name="FluidCells">Cells a fluid filled.</param>
public sealed record DressingCountsDto(int Plants, int Boulders, int Trees, int FluidCells);

/// <summary>Both views of one placed prop (POST /api/terrain/prop-preview), produced by running the real pass
/// over a sample patch.</summary>
/// <param name="Plan">The patch from above, as SVG — where a path's paving and an area's density read.
/// <c>?format=png&amp;view=plan</c> answers the same view as an image.</param>
/// <param name="Section">The same patch cut open, as SVG — the only view a tree's silhouette or a boulder's
/// profile against the ground is visible in. <c>?format=png&amp;view=section</c> answers it as an image.</param>
/// <param name="Counts">What the pass placed, so a knob doing nothing is told apart from one whose effect is
/// too small to see at card size.</param>
public sealed record DressingPreviewDto(string Plan, string Section, DressingCountsDto Counts);

/// <summary>A prop previewed against a theme (POST /api/terrain/prop-preview): the prop's own JSON, and the
/// terrain finish it stands on — what the paint leaves on top is exactly what decides whether flora grows at
/// all and what a path may repaint, so a preview that ignored the theme would promise a meadow on a plaza.
/// <para>The prop arrives at whatever position it was placed at; the preview re-centres it on the sample, so a
/// card shows the prop rather than the empty corner of the map it happens to sit in.</para></summary>
/// <param name="PropJson">The prop's own JSON — one entry of a dressing document, at whatever position it was
/// placed at.</param>
/// <param name="ThemeJson">The painter's theme JSON the prop stands on. Absent previews it on the built-in
/// finish, which is a different question from how it will look on the map.</param>
public sealed record PropPreviewRequest(string PropJson, string? ThemeJson);

/// <summary>One option a prop's picker offers, as a card.</summary>
/// <param name="Key">What a prop names the option by.</param>
/// <param name="Label">The option as an author reads it.</param>
/// <param name="Svg">The card picture, drawn by the algorithm the export runs.</param>
/// <param name="Defaults">The other settings the option brings, as a JSON patch.</param>
public sealed record PropOptionDto(string Key, string Label, string Svg, string? Defaults = null);
