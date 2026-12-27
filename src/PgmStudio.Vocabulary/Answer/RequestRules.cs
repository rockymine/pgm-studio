using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary;

/// <summary>
/// The rules a request itself fires, as opposed to a gate reading a document it understood.
///
/// <para>Every other family <c>GET /api/rules</c> lists is owned by the gate that asks it. These are owned by
/// the request, not by the map: a document that could not be read at all, a subject the route names and the
/// studio does not have, a request that conflicts with what is stored, a stored document the studio cannot
/// read back, and a fault that is the studio's own.</para>
///
/// <para>They sit beside <see cref="Finding"/> rather than at the API boundary, because the boundary is not
/// the only place that knows one: the document editors behind the entity write routes raise <c>RQ1</c>, <c>RQ4</c> and
/// <c>RQ5</c> from inside <c>Pgm.Editing</c>. A rule id has one home — a second <c>const</c> aliasing one that
/// exists is two rules, which <c>docs/refusals.md</c> names under <i>Adding one</i> — so it lives in the
/// lowest project every caller can already reach.</para>
/// </summary>
public static class RequestRules
{
    /// <summary>A request's body or parameter is not in the form the route reads.</summary>
    /// <remarks>Send the request again with the field the finding names set to a value of the form the route
    /// reads.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "unreadable request", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.Request])]
    public const string Unreadable = "RQ1";

    /// <summary>The studio failed to answer a request.</summary>
    /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "unhandled fault", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string Unhandled = "RQ2";

    /// <summary>A request's document names a field that the document of its tool does not have, or that the
    /// request does not read.</summary>
    /// <remarks>Either change the field the finding names to a field the document of the tool has, or send the
    /// request with the <c>layers</c> that read it.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Request, Name = "field not read", Group = CriteriaGroups.Reading)]
    public const string Unread = "RQ3";

    /// <summary>The path of a request names a map, a library entry or a document that the studio does not
    /// have.</summary>
    /// <remarks>Either send the request again with the <c>slug</c> or <c>id</c> in its path set to one the studio
    /// has, or send the request that writes the document first, then send the request again.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "no such subject", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NoSuchSubject = "RQ4";

    /// <summary>A request adds a map, an entry or an id with the same name as one the studio or the document
    /// holds.</summary>
    /// <remarks>Send the request again with another <c>name</c>, <c>slug</c> or <c>id</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "map name or id taken", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string Taken = "RQ5";

    /// <summary>The studio failed to read a document it stored.</summary>
    /// <remarks>Send the request that writes the document again, then report the error with the <c>error</c> and
    /// <c>message</c> of the response if the request is refused again.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Request, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "stored document unreadable", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.Request])]
    public const string StoredUnreadable = "RQ6";

    /// <summary>A request signed in as nobody on the whitelist may not write, build a view or read a
    /// note.</summary>
    /// <remarks>Either send the request again signed in as a person on the whitelist, or ask an admin to invite the
    /// person.</remarks>
    [Rule(RuleCategory.Forbidden, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "signed out", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string SignedOut = "RQ7";

    /// <summary>The person a request is signed in as may not do what the request asks.</summary>
    /// <remarks>Either ask the map's owner to credit the person as an author, or ask an admin to send the
    /// request.</remarks>
    [Rule(RuleCategory.Forbidden, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "not permitted", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NotPermitted = "RQ8";

    /// <summary>The studio has no Discord application.</summary>
    /// <remarks>Ask the person who runs the studio to set <c>Discord:ClientId</c> and
    /// <c>Discord:ClientSecret</c>.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "sign-in unavailable", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string SignInUnavailable = "RQ9";

    /// <summary>The studio has no Minecraft block textures.</summary>
    /// <remarks>Either ask the person who runs the studio to set <c>Textures:Jar</c> to a 1.8.9 client jar, or ask
    /// them to set <c>Textures:AcceptMojangEula</c> to <c>true</c>.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "textures unavailable", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string TexturesUnavailable = "RQ10";

    /// <summary>The build queue did not answer a request with a turn within 60 seconds.</summary>
    /// <remarks>Wait 10 seconds, then send the request again.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Request, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "queue busy", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string Busy = "RQ11";

    /// <summary>The studio has no agent to hand notes to.</summary>
    /// <remarks>Ask the person who runs the studio to set <c>Notes:Agent:Fire</c> and
    /// <c>Notes:Agent:Token</c>.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "agent unavailable", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string AgentUnavailable = "RQ12";

    /// <summary>A request states a revision of the map that is not the revision the studio holds.</summary>
    /// <remarks>Send the request again with <c>If-Match</c> set to the revision the finding names.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "stale revision", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string StaleRevision = "RQ13";

    /// <summary>A request deletes a library entry, and another entry or a map still uses it.</summary>
    /// <remarks>Change the entries the finding names until none uses the entry, then send the request
    /// again.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "entry in use", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string InUse = "RQ14";

    /// <summary>The straight-down view of a map may not be deleted.</summary>
    /// <remarks>Send the request again with <c>id</c> set to another view.</remarks>
    [Rule(RuleCategory.Forbidden, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "view kept", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string KeptView = "RQ15";

    /// <summary>A hand-off has no open note, or no note written since the last hand-off.</summary>
    /// <remarks>Wait until a note is written, then send the request again.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "nothing to hand over", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string NothingToHandOver = "RQ16";

    /// <summary>A read has no ground, block or spot to stand on where the request asks.</summary>
    /// <remarks>Either change the request until it names ground the world has, or add a shape to <c>shapes</c>
    /// that makes ground where it asks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Request, RuleConcern.World, Stops = RuleStop.Read,
        Name = "nothing to read", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string NothingToRead = "RQ17";

    /// <summary>The build queue has no room for another request, from the studio or from one person.</summary>
    /// <remarks>Wait 10 seconds, then send the request again.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Request, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "queue full", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string QueueFull = "RQ18";

    /// <summary>The service of the agent failed to take the notes the studio handed it.</summary>
    /// <remarks>Wait 1 minute, then send the request again.</remarks>
    [Rule(RuleCategory.Unavailable, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "agent refused", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string AgentRefused = "RQ19";

    /// <summary>A person waiting for approval may not own more maps than the studio's limit.</summary>
    /// <remarks>Either ask an admin to approve the person, or send the request again once the person owns fewer
    /// maps.</remarks>
    [Rule(RuleCategory.Forbidden, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "map limit", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string MapLimit = "RQ20";

    /// <summary>Two people on the studio may not hold the same Minecraft account.</summary>
    /// <remarks>Either send the request again with the person's own Minecraft account, or ask an admin to move the
    /// account.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "account taken", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string AccountTaken = "RQ21";

    /// <summary>The studio has no route with the path and the verb of a request.</summary>
    /// <remarks>Send the request again with the path and the verb of a route the studio has.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "no such address", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NoSuchAddress = "RQ22";
}
