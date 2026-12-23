using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>
/// Everything wrong with a map right now, as far as its stored documents can say.
///
/// <para>Every other gate in the studio is reached through the step it lives behind, so a fault authored at
/// one step is heard at another — a driver's loop is <em>act and hope the next call mentions it</em> rather
/// than <em>act, then ask</em>. This is the asking. It calls the gates rather than restating them, since a
/// summary that re-implements one is a second copy free to disagree with it.</para>
///
/// <para><b>A read does not pay for a build.</b> Which gates can answer is decided by which documents the map
/// holds, and every gate needing the rasterized world is named in <see cref="Unasked"/> rather than costing
/// seconds on a call that wanted the plan.</para>
/// </summary>
/// <param name="Progress">Where the map has got to, which is what decides how much of the list can be
/// answered.</param>
/// <param name="Findings">Everything the gates the stored documents can reach had to say.</param>
/// <param name="Unasked">The checks this read did not ask, one report for each reason, its subjects the gates.</param>
public sealed record MapFindingsDto(
    [property: WordSet(typeof(MapProgress))] string Progress,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<Finding> Unasked)
{
    /// <summary>Whether anything here stops the work — the same question <c>Findings.Refuses</c> answers, so a
    /// caller reads it by the same name it reads every other gate by rather than counting.</summary>
    [JsonPropertyName("refuses")]
    public bool Refuses => Findings.Any(finding => finding.Refuses);
}
