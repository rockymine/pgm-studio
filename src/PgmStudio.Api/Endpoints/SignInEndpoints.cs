using FastEndpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Access;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>What the sign-in routes share: the refusal for a studio with no Discord application, sending the
/// browser to Discord, and the one kind of place a browser is sent back to.</summary>
internal static class SignIn
{
    public static async Task<bool> UnavailableAsync(HttpContext http, IConfiguration configuration, CancellationToken ct)
    {
        if (DiscordSignIn.Configured(configuration)) return false;
        await Refusals.WriteAsync(http, 503, "sign-in unavailable",
            [new Finding(RequestRules.SignInUnavailable,
                "the studio has no Discord application")], ct);
        return true;
    }

    /// <summary>The <c>Challenge</c> that sends the browser to Discord, carrying the invitation if there is one
    /// and the page to come back to.</summary>
    public static IResult Challenge(HttpContext http, string? invite)
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = $"/api/auth/discord/complete?returnUrl={Uri.EscapeDataString(ReturnUrl(http))}",
        };
        if (invite is not null) properties.Items[DiscordSignIn.InviteItem] = invite;
        return Results.Challenge(properties, [DiscordSignIn.Scheme]);
    }

    /// <summary>The page to land on once signed in: the <c>returnUrl</c> asked for when it is a path on this
    /// studio, and the start page otherwise, so a sign-in link cannot be made to send anyone elsewhere.</summary>
    public static string ReturnUrl(HttpContext http) =>
        http.Request.Query["returnUrl"].ToString() is { Length: > 0 } asked
        && asked.StartsWith('/') && !asked.StartsWith("//") && !asked.StartsWith("/\\")
            ? asked
            : "/";
}

/// <summary>GET /api/auth/discord — sign in with a Discord account already bound to someone on the whitelist.
/// Sends the browser to Discord, and back to <c>returnUrl</c> once signed in.</summary>
[Operation(Area.Access, "Sign in with Discord")]
public sealed class DiscordSignInEndpoint(IConfiguration configuration) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/auth/discord");
        Description(b => b.ClearDefaultProduces(204).Produces(302).Refuses(503));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SignIn.UnavailableAsync(HttpContext, configuration, ct)) return;
        await Send.ResultAsync(SignIn.Challenge(HttpContext, invite: null));
    }
}

/// <summary>GET /api/auth/invite/{code} — follow an invitation: the Discord account that signs in through it is
/// bound to the person it was issued for.</summary>
[Operation(Area.Access, "Follow an invitation and sign in with Discord")]
public sealed class InviteFollowEndpoint(IConfiguration configuration, StudioUserStore users) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/auth/invite/{code}");
        Description(b => b.ClearDefaultProduces(204).Produces(302).Refuses(404, 503));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await SignIn.UnavailableAsync(HttpContext, configuration, ct)) return;
        var code = Route<string>("code") ?? "";
        if (await users.GetByInviteAsync(StudioSecret.HashOf(code), DateTime.UtcNow, ct) is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no such invitation",
                [new Finding(RequestRules.NoSuchSubject,
                    "the invitation in the path of the request is not open")], ct);
            return;
        }
        await Send.ResultAsync(SignIn.Challenge(HttpContext, code));
    }
}

/// <summary>GET /api/auth/discord/complete — where a sign-in lands once Discord has answered: decides who the
/// Discord account is, writes the session, and sends the browser on. A Discord account the whitelist does not
/// hold, signing in without an invitation, is sent to <c>/join</c> to name its Minecraft account, with what
/// Discord answered kept in the short-lived Discord cookie until it does. The Discord application never names this
/// route; it names <c>/api/auth/discord/callback</c>, which the Discord scheme answers and forwards here.</summary>
[Operation(Area.Access, "Finish a Discord sign-in")]
public sealed class DiscordCompleteEndpoint(StudioUserStore users) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/auth/discord/complete");
        Description(b => b.ClearDefaultProduces(204).Produces(302).Refuses(401, 403));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var answered = await HttpContext.AuthenticateAsync(DiscordSignIn.ExternalScheme);
        if (!answered.Succeeded
            || answered.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value is not { Length: > 0 } discordId)
        {
            await Refusals.WriteAsync(HttpContext, 401, "not signed in",
                [new Finding(RequestRules.SignedOut, "the answer of Discord does not name who is signing in")], ct);
            return;
        }

        answered.Properties!.Items.TryGetValue(DiscordSignIn.InviteItem, out var invite);
        if (await DiscordSignIn.ResolveAsync(users, discordId, invite, ct) is not { } person)
        {
            if (invite is null)
            {
                await Send.RedirectAsync($"/join?returnUrl={Uri.EscapeDataString(SignIn.ReturnUrl(HttpContext))}");
                return;
            }
            await HttpContext.SignOutAsync(DiscordSignIn.ExternalScheme);
            await Refusals.WriteAsync(HttpContext, 403, "not permitted",
                [new Finding(RequestRules.NotPermitted, "the invitation the Discord account followed is not open")], ct);
            return;
        }

        await HttpContext.SignOutAsync(DiscordSignIn.ExternalScheme);
        await users.NoteDiscordNameAsync(person.Uuid, DiscordSignIn.NameOf(answered.Principal), ct);
        // Persistent, so the cookie carries its thirty-day expiry and outlives the browser that signed in.
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, DiscordSignIn.SessionOf(person),
            new AuthenticationProperties { IsPersistent = true });
        await Send.RedirectAsync(SignIn.ReturnUrl(HttpContext));
    }
}

/// <summary>GET /api/auth/join — the Discord account waiting on <c>/join</c> to name its Minecraft account:
/// <c>{discordName}</c>. 401 where no sign-in is waiting, or it lapsed.</summary>
[Operation(Area.Access, "Name the Discord account waiting to join")]
public sealed class JoinStateEndpoint : EndpointWithoutRequest<JoinStateDto>
{
    public override void Configure()
    {
        Get("/auth/join");
        AllowAnonymous();
        Description(b => b.Refuses(401));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var waiting = await HttpContext.AuthenticateAsync(DiscordSignIn.ExternalScheme);
        if (!waiting.Succeeded)
        {
            await Join.RefuseLapsedAsync(HttpContext, ct);
            return;
        }
        await Send.OkAsync(new JoinStateDto(DiscordSignIn.NameOf(waiting.Principal) ?? ""), ct);
    }
}

/// <summary>POST /api/auth/join <c>{player}</c> — a Discord account the whitelist does not hold names its Minecraft
/// account and joins, waiting for approval (<c>docs/access.md</c>, <i>Signing yourself up</i>): it is put on the
/// whitelist as <c>unapproved</c>, bound to the Discord account, and signed in. 404 for a name no Minecraft account
/// answers to, 409 <c>RQ21</c> for an account already someone's, 401 where no sign-in is waiting.</summary>
[Operation(Area.Access, "Join the studio with a Minecraft account")]
public sealed class JoinEndpoint(StudioUserStore users, PlayerLookup players, AccessOptions access)
    : Endpoint<JoinRequest, StudioUserDto>
{
    public override void Configure()
    {
        Post("/auth/join");
        AllowAnonymous();
        Description(b => b.Refuses(401, 404, 409));
    }

    public override async Task HandleAsync(JoinRequest request, CancellationToken ct)
    {
        var waiting = await HttpContext.AuthenticateAsync(DiscordSignIn.ExternalScheme);
        if (!waiting.Succeeded
            || waiting.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value is not { Length: > 0 } discordId)
        {
            await Join.RefuseLapsedAsync(HttpContext, ct);
            return;
        }
        var discordName = DiscordSignIn.NameOf(waiting.Principal);
        // A Discord account already bound to someone is that person: it signs in rather than joining twice.
        var person = await users.GetByDiscordAsync(discordId, ct);
        if (person is null)
        {
            if (await players.ResolveAsync(request.Player, ct) is not { } account)
            {
                await Refusals.WriteAsync(HttpContext, 404, "no player",
                    [new Finding(RequestRules.NoSuchSubject,
                        $"no Minecraft account answers to '{request.Player}'", Field: "player")], ct);
                return;
            }
            if (access.Admins.Contains(account.Uuid) || await users.GetAsync(account.Uuid, ct) is not null)
            {
                await Refusals.WriteAsync(HttpContext, 409, "account taken",
                    [new Finding(RequestRules.AccountTaken,
                        $"the Minecraft account {account.Name} is already someone's on the studio", Field: "player")], ct);
                return;
            }
            person = await users.JoinAsync(account.Uuid, account.Name, discordId, discordName, ct);
        }
        await HttpContext.SignOutAsync(DiscordSignIn.ExternalScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, DiscordSignIn.SessionOf(person),
            new AuthenticationProperties { IsPersistent = true });
        await Send.OkAsync(UserPutEndpoint.Dto(person, access), ct);
    }
}

internal static class Join
{
    /// <summary>No sign-in waits to name its account: none was started, or the fifteen minutes it waits lapsed.</summary>
    public static Task RefuseLapsedAsync(HttpContext http, CancellationToken ct) =>
        Refusals.WriteAsync(http, 401, "not signed in",
            [new Finding(RequestRules.SignedOut, "no Discord sign-in is waiting to join")], ct);
}

/// <summary>POST /api/auth/sign-out — end the session. Open to anyone, signed in or not.</summary>
[Operation(Area.Access, "Sign out")]
public sealed class SignOutEndpoint : EndpointWithoutRequest<AppliedDto>
{
    public override void Configure()
    {
        Post("/auth/sign-out");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await Send.OkAsync(new AppliedDto(), ct);
    }
}

/// <summary>POST /api/users/{uuid}/invite — open an invitation for someone on the whitelist, replacing any open
/// one, and answer the link to hand them. Admin only, and within <see cref="WhitelistKeeping"/>: an admin
/// invites a member nobody signs in as yet, and an owner anyone but another owner.</summary>
[Operation(Area.Access, "Open an invitation for someone on the whitelist")]
public sealed class UserInviteEndpoint(StudioUserStore users, Callers callers, AccessOptions access)
    : EndpointWithoutRequest<InviteDto>
{
    public override void Configure()
    {
        Post("/users/{uuid}/invite");
        Policies(AccessPolicies.Admin);
        Description(b => b.Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var uuid = Route<string>("uuid") ?? "";
        var caller = await callers.OfAsync(HttpContext, ct);
        if (await users.GetAsync(uuid, ct) is { } person
            && WhitelistKeeping.RefusalFor(caller, access, uuid, person, WhitelistKeeping.Change.Invite) is { } refused)
        {
            await WhitelistKeeping.RefuseAsync(HttpContext, refused, ct);
            return;
        }
        var (code, hash) = StudioSecret.New();
        var expiresAt = DateTime.UtcNow + DiscordSignIn.InviteLifetime;
        if (!await users.OpenInviteAsync(uuid, hash, expiresAt, ct))
        {
            await Refusals.NotFoundAsync(HttpContext, "whitelisted person", ct, uuid);
            return;
        }
        var link = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}/api/auth/invite/{code}";
        await Send.OkAsync(new InviteDto(link, expiresAt), ct);
    }
}
