# CodeBrix.WebPlatform Blueprints: Security and authentication

These recipes cover signing in, staying signed in and signing out, and the
rules every answer of a platform site follows. The backend half comes first:
an access token and a refresh token in HttpOnly cookies scoped to the API,
short-lived signed access tokens that name the user and the session, JwtBearer
reading the token from its cookie and checking the session on every request
so a sign-out takes effect at once, passwords checked without revealing which
usernames exist, refresh tokens stored only as hashes and rotated in one
statement that also catches a reused token, the one action that renews an
expired session, sign-out in every tab, a password change that ends every
other session, and rate limits with the standard error body. The frontend
half follows: the sign-in and register pages, sending a signed-out visitor to
sign-in and back without opening a redirect to another site, signing out at
once, and carrying sign-in across several applications of one site.

Then the rules that hold with or without sign-in: every record scoped to the
signed-in user, the request marker a backend declares even when nothing needs
sign-in, the hub Origin check and the dev server's origin in Development, and
the Content-Security-Policy - strict enough that only WebAssembly compilation
is allowed, kept as a setting, and what it means for frontend code such as the
tab title. The file ends with private downloads: one user's file kept out of
every cache, and user text kept as text in a workbook.

Reach for this file when you add sign-in to a site, open an action or a hub
to anonymous visitors, serve one user's data as a file, or meet a policy
violation in the browser console. Blocks introduced by `// Pattern` show a
technique no application in this repository demonstrates; they are
illustrative and name no source file.

This file is one of the CodeBrix.WebPlatform blueprints. The [index](BLUEPRINTS-Index.md)
lists every recipe across all of the blueprint files and explains the
conventions the code blocks follow.

## Recipes in this file

- [Keep the access and refresh tokens in HttpOnly cookies scoped to the API](#keep-the-access-and-refresh-tokens-in-httponly-cookies-scoped-to-the-api)
- [Issue short-lived signed access tokens that name the user and the session](#issue-short-lived-signed-access-tokens-that-name-the-user-and-the-session)
- [Configure JwtBearer to read the access token from a cookie](#configure-jwtbearer-to-read-the-access-token-from-a-cookie)
- [Read the user and session ids from the principal](#read-the-user-and-session-ids-from-the-principal)
- [Check a password without revealing which usernames exist](#check-a-password-without-revealing-which-usernames-exist)
- [Start a session when the user registers or signs in](#start-a-session-when-the-user-registers-or-signs-in)
- [Let the frontend ask who is signed in](#let-the-frontend-ask-who-is-signed-in)
- [Mark the one action that renews an expired session](#mark-the-one-action-that-renews-an-expired-session)
- [Store only a hash of the refresh token and rotate it on every refresh](#store-only-a-hash-of-the-refresh-token-and-rotate-it-on-every-refresh)
- [Rotate the refresh token in one UPDATE and catch a reused token](#rotate-the-refresh-token-in-one-update-and-catch-a-reused-token)
- [Sign out at once, in every tab of the session](#sign-out-at-once-in-every-tab-of-the-session)
- [Change the password and end every other session](#change-the-password-and-end-every-other-session)
- [Rate-limit sign-in, register and refresh with the standard 429 body](#rate-limit-sign-in-register-and-refresh-with-the-standard-429-body)
- [Sign in and go on to where the user was heading](#sign-in-and-go-on-to-where-the-user-was-heading)
- [Create an account and let the session effect take the user in](#create-an-account-and-let-the-session-effect-take-the-user-in)
- [Send a signed-out visitor to sign-in and bring them back](#send-a-signed-out-visitor-to-sign-in-and-bring-them-back)
- [Accept a return path only when it stays inside the application](#accept-a-return-path-only-when-it-stays-inside-the-application)
- [Sign out at once and tell the server in a task that outlives the page](#sign-out-at-once-and-tell-the-server-in-a-task-that-outlives-the-page)
- [Carry sign-in across applications with a cookie the API path receives](#carry-sign-in-across-applications-with-a-cookie-the-api-path-receives)
- [Scope every read and write to the signed-in user](#scope-every-read-and-write-to-the-signed-in-user)
- [Declare the request marker even when nothing needs sign-in](#declare-the-request-marker-even-when-nothing-needs-sign-in)
- [Accept the dev server's origin for hubs in Development only](#accept-the-dev-servers-origin-for-hubs-in-development-only)
- [Send a Content-Security-Policy that lets WebAssembly compile and nothing more](#send-a-content-security-policy-that-lets-webassembly-compile-and-nothing-more)
- [Set the Content-Security-Policy from the application's own settings](#set-the-content-security-policy-from-the-applications-own-settings)
- [Set the browser tab's title without document::Title](#set-the-browser-tabs-title-without-documenttitle)
- [Keep one user's generated file out of every cache](#keep-one-users-generated-file-out-of-every-cache)
- [Keep text that looks like a formula as text in a workbook](#keep-text-that-looks-like-a-formula-as-text-in-a-workbook)

## Related blueprints

- [BLUEPRINTS-BackendContractAndClient.md](BLUEPRINTS-BackendContractAndClient.md) - the request marker declaration, the error bodies and the generated client's session refresh
- [BLUEPRINTS-LiveUpdates-HubsAndClients.md](BLUEPRINTS-LiveUpdates-HubsAndClients.md) - hubs that need sign-in, and the Origin check they rely on
- [BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md](BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md) - telling the connections of a session that it ended
- [BLUEPRINTS-StateAndDataFlow.md](BLUEPRINTS-StateAndDataFlow.md) - the session signal the frontend recipes read
- [BLUEPRINTS-PostgreSqlDataAccess.md](BLUEPRINTS-PostgreSqlDataAccess.md) - the sessions table and the per-user repositories
- [BLUEPRINTS-BackendGeneratedDocuments.md](BLUEPRINTS-BackendGeneratedDocuments.md) - the CSV, workbook and other files built from the signed-in user's data
- [BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md](BLUEPRINTS-Testing-EndpointsSecurityAndHubs.md) - tests of the cookies, the marker, the headers and the rate limits
- [BLUEPRINTS-NotYetCovered.md](BLUEPRINTS-NotYetCovered.md) - a backend behind a reverse proxy (forwarded headers, rate limits by the visitor's real address) and a limit on the size of a request body

---

## Sessions on the backend

### Keep the access and refresh tokens in HttpOnly cookies scoped to the API

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/AuthCookieTests.cs`

**When you want this.** The frontend is WebAssembly in the same site, so the
session can ride in cookies the page's code can never read, sent only where
they are needed.

**The shape.** Two cookies, both HttpOnly, Secure, SameSite=Strict and
essential. The short-lived access token's cookie is scoped to `/api`, so every
API call and every hub carries it; the long-lived refresh token's cookie is
scoped to `/api/auth`, so it travels only to the sign-in routes. Clearing uses
the same options, so the browser matches the cookies it deletes.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/AuthCookies.cs
/// <summary>
/// The two authentication cookies. Both are HttpOnly, Secure and SameSite=Strict; the access
/// cookie is sent to every API route, the refresh cookie only to the auth routes.
/// </summary>
public static class AuthCookies
{
    /// <summary>The access token cookie.</summary>
    public const string AccessCookie = "ws_access";

    /// <summary>The refresh token cookie.</summary>
    public const string RefreshCookie = "ws_refresh";

    /// <summary>The path of the access cookie.</summary>
    public const string AccessPath = "/api";

    /// <summary>The path of the refresh cookie.</summary>
    public const string RefreshPath = "/api/auth";

    /// <summary>Sets both cookies.</summary>
    /// <param name="response">The response.</param>
    /// <param name="accessToken">The access token.</param>
    /// <param name="accessExpiresAt">When the access token expires (UTC).</param>
    /// <param name="refreshToken">The refresh token.</param>
    /// <param name="refreshExpiresAt">When the refresh token expires (UTC).</param>
    public static void Set(HttpResponse response, string accessToken, DateTime accessExpiresAt, string refreshToken,
        DateTime refreshExpiresAt)
    {
        response.Cookies.Append(AccessCookie, accessToken, Options(AccessPath, accessExpiresAt));
        response.Cookies.Append(RefreshCookie, refreshToken, Options(RefreshPath, refreshExpiresAt));
    }

    /// <summary>Tells the browser to drop both cookies.</summary>
    /// <param name="response">The response.</param>
    public static void Clear(HttpResponse response)
    {
        response.Cookies.Delete(AccessCookie, Options(AccessPath, null));
        response.Cookies.Delete(RefreshCookie, Options(RefreshPath, null));
    }

    private static CookieOptions Options(string path, DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = path,
        Expires = expiresAt.HasValue ? new DateTimeOffset(expiresAt.Value, TimeSpan.Zero) : null,
        IsEssential = true,
    };
}
```

**Watch for.**
- A browser sends a cookie only below its path, so a hub that needs sign-in
  must be served under `/api` (the sample's are under `/api/hubs`).
- Secure cookies need HTTPS, in development too: the sample runs on the
  ASP.NET Core development certificate, and its test hosts use an `https`
  base address for the same reason.
- The state-changing REST calls are also covered by the Backend library's
  X-Requested-With check; a WebSocket upgrade is not, so the hubs rely on its
  Origin check (see "Map every hub at the path its WireHub attribute
  declares" in BLUEPRINTS-LiveUpdates-HubsAndClients.md).

### Issue short-lived signed access tokens that name the user and the session

**When you want this.** The access cookie carries a token the backend can
check without a database round trip for its signature and lifetime, and that
names the sign-in session so a sign-out can revoke it.

**The shape.** A singleton issuer, built from the settings, signs a JWT with
HMAC-SHA256 through `JsonWebTokenHandler`. The token carries the user id
(`sub`), the session id (`sid`) and a random `jti`, with the issuer as its own
audience and the configured lifetime.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/AccessTokenIssuer.cs
/// <summary>Issues the short-lived access tokens: HMAC-SHA256 JWTs carrying the user and session ids.</summary>
public sealed class AccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials;
    private readonly string _issuer;
    private readonly TimeSpan _lifetime;

    /// <summary>Creates the issuer.</summary>
    /// <param name="settings">The signing key, issuer and token lifetime.</param>
    public AccessTokenIssuer(WorkSiteSettings settings)
    {
        _credentials = new SigningCredentials(CreateKey(settings.Jwt.SigningKey), SecurityAlgorithms.HmacSha256);
        _issuer = settings.Jwt.Issuer;
        _lifetime = TimeSpan.FromMinutes(settings.Auth.AccessTokenMinutes);
    }

    /// <summary>The signing key for a configured secret.</summary>
    /// <param name="signingKey">The secret.</param>
    /// <returns>The key.</returns>
    public static SymmetricSecurityKey CreateKey(string signingKey)
        => new(Encoding.UTF8.GetBytes(signingKey));

    /// <summary>Issues a token for a session.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="sessionId">The session.</param>
    /// <returns>The token and when it expires (UTC).</returns>
    public (string Token, DateTime ExpiresAt) Issue(Guid userId, Guid sessionId)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now + _lifetime;
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _issuer,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Claims = new Dictionary<string, object>
            {
                [AuthClaims.UserId] = userId.ToString(),
                [AuthClaims.SessionId] = sessionId.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            },
            SigningCredentials = _credentials,
        });
        return (token, expiresAt);
    }
}
```

**Watch for.** `CreateKey` is public and static because the validating side
(`JwtBearerConfigurator`) must build the same key from the same setting.

### Configure JwtBearer to read the access token from a cookie

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/AuthenticationRequiredTests.cs`
and `Hubs/HubAuthenticationTests.cs`

**When you want this.** ASP.NET Core's JwtBearer reads the `Authorization`
header by default; the token is in a cookie instead. You also want a sign-out
to take effect at once (not when the token expires) and the platform's empty
401 when a request is not signed in.

**The shape.** JwtBearer is added with no inline options; a class
implementing `IConfigureNamedOptions<JwtBearerOptions>` is registered as a
singleton and gets the settings by injection. Its events read the token from
the access cookie, fail validation when the token's session is no longer live
in the database, and turn the challenge into a bare 401.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, JwtBearerConfigurator>();
        services.AddAuthorization();
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/JwtBearerConfigurator.cs
/// <summary>
/// Configures JwtBearer to read the token from the <c>ws_access</c> cookie, to check after
/// validation that the token's session is still live (so logging out takes effect at once), and
/// to answer 401 with an empty body.
/// </summary>
public sealed class JwtBearerConfigurator : IConfigureNamedOptions<JwtBearerOptions>
{
    private readonly WorkSiteSettings _settings;

    /// <summary>Creates the configurator.</summary>
    /// <param name="settings">The signing key and issuer.</param>
    public JwtBearerConfigurator(WorkSiteSettings settings)
    {
        _settings = settings;
    }

    /// <inheritdoc />
    public void Configure(string name, JwtBearerOptions options)
    {
        if (name == JwtBearerDefaults.AuthenticationScheme)
        {
            Configure(options);
        }
    }

    /// <inheritdoc />
    public void Configure(JwtBearerOptions options)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _settings.Jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = _settings.Jwt.Issuer,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = AccessTokenIssuer.CreateKey(_settings.Jwt.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaims.UserId,
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Cookies[AuthCookies.AccessCookie];
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var userId = AuthClaims.TryGetGuid(context.Principal, AuthClaims.UserId);
                var sessionId = AuthClaims.TryGetGuid(context.Principal, AuthClaims.SessionId);
                if (!userId.HasValue || !sessionId.HasValue)
                {
                    context.Fail("The access token does not name a user and a session.");
                    return;
                }

                var sessions = context.HttpContext.RequestServices.GetRequiredService<ISessionRepository>();
                if (!await sessions.IsLiveAsync(sessionId.Value, userId.Value, context.HttpContext.RequestAborted))
                {
                    context.Fail("The session has been signed out or has expired.");
                }
            },
            OnChallenge = context =>
            {
                //The contract's 401 has an empty body and no other detail.
                context.HandleResponse();
                context.Response.StatusCode = 401;
                return Task.CompletedTask;
            },
        };
    }
}
```

**Watch for.**
- `MapInboundClaims = false` keeps the claim names as written (`sub`, `sid`),
  which `AuthClaims` reads.
- `OnChallenge` calls `HandleResponse()` so JwtBearer writes nothing of its
  own; the comment states the rule: the contract's 401 has an empty body and
  no other detail. The frontend reads that as `ApiError::Unauthorized` and
  answers it with one session refresh and a retry.
- The session check is a repository call on every authenticated request,
  the price of an immediate sign-out.
- Registering the configurator through DI (instead of a lambda in
  `AddJwtBearer`) lets it take `WorkSiteSettings`, which are read lazily.

### Read the user and session ids from the principal

**When you want this.** Controllers, hubs and the SignalR user id provider all
need the signed-in user's id, and some need the session id, from the same
claims.

**The shape.** A static class holds the claim names and three helpers: a
throwing `GetUserId` for code that requires sign-in, a nullable
`GetSessionId`, and a null-safe `TryGetGuid` used by the code that may run
without a valid principal.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/AuthClaims.cs
/// <summary>The claims an access token carries, and helpers to read them.</summary>
public static class AuthClaims
{
    /// <summary>The user id claim (JWT <c>sub</c>).</summary>
    public const string UserId = "sub";

    /// <summary>The session id claim (JWT <c>sid</c>).</summary>
    public const string SessionId = "sid";

    /// <summary>The signed-in user's id.</summary>
    /// <param name="principal">The authenticated principal.</param>
    /// <returns>The user id.</returns>
    /// <exception cref="InvalidOperationException">The principal carries no valid user id.</exception>
    public static Guid GetUserId(this ClaimsPrincipal principal)
        => TryGetGuid(principal, UserId) ?? throw new InvalidOperationException("The request is not signed in.");

    /// <summary>The id of the signed-in session, or null.</summary>
    /// <param name="principal">The principal.</param>
    /// <returns>The session id, or null when not signed in.</returns>
    public static Guid? GetSessionId(this ClaimsPrincipal principal) => TryGetGuid(principal, SessionId);

    /// <summary>Reads a claim as a Guid.</summary>
    /// <param name="principal">The principal.</param>
    /// <param name="type">The claim type.</param>
    /// <returns>The value, or null when missing or not a Guid.</returns>
    public static Guid? TryGetGuid(ClaimsPrincipal principal, string type)
    {
        var value = principal?.FindFirst(type)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
```

### Check a password without revealing which usernames exist

**When you want this.** Sign-in by username or email. An attacker timing the
answers must not learn which identifiers exist, and old password hashes
should be upgraded as users sign in.

**The shape.** The checker hashes a dummy password once at construction. An
unknown identifier still costs one hash verification against the dummy hash.
A known one is verified with ASP.NET Core Identity's `IPasswordHasher<User>`;
`SuccessRehashNeeded` stores a fresh hash.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/CredentialChecker.cs
/// <summary>
/// Checks a sign-in identifier and password. An unknown identifier still costs one hash
/// verification, so response times do not reveal which usernames exist.
/// </summary>
public sealed class CredentialChecker
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher<User> _hasher;
    private readonly string _dummyHash;

    /// <summary>Creates the checker.</summary>
    /// <param name="users">The user store.</param>
    /// <param name="hasher">The password hasher.</param>
    public CredentialChecker(IUserRepository users, IPasswordHasher<User> hasher)
    {
        _users = users;
        _hasher = hasher;
        _dummyHash = hasher.HashPassword(new User(), "not-a-real-password");
    }

    /// <summary>Returns the user when the password is right for the identifier; otherwise null.</summary>
    /// <param name="identifier">A username or an email address.</param>
    /// <param name="password">The password.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The user, or null.</returns>
    public async Task<User> CheckAsync(string identifier, string password, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdentifierAsync(identifier, cancellationToken);
        if (user == null)
        {
            _hasher.VerifyHashedPassword(new User(), _dummyHash, password ?? string.Empty);
            return null;
        }

        return await CheckAsync(user, password, cancellationToken) ? user : null;
    }

    /// <summary>Whether the password is right for the user; upgrades an outdated hash on success.</summary>
    /// <param name="user">The user.</param>
    /// <param name="password">The password.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>True when the password matches.</returns>
    public async Task<bool> CheckAsync(User user, string password, CancellationToken cancellationToken)
    {
        var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? string.Empty);
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            await _users.UpdatePasswordHashAsync(user.Id, _hasher.HashPassword(user, password), cancellationToken);
        }

        return result != PasswordVerificationResult.Failed;
    }
}
```

**Watch for.** `IPasswordHasher<User>` is registered as
`PasswordHasher<User>` in `AddWorkSite`; only the hasher is used, not the rest
of ASP.NET Core Identity.

### Start a session when the user registers or signs in

**When you want this.** Registration and sign-in both end with the user
signed in: a session row and both cookies, in one place.

**The shape.** `SessionService.StartAsync` creates the session with the hash
of a new refresh token, issues an access token for it and sets both cookies
on the response. The sign-in action checks the identifier and password, then
calls it and answers the public user.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/SessionService.cs
    /// <summary>Signs a user in: creates a session and sets both cookies.</summary>
    /// <param name="response">The response that carries the cookies.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new session.</returns>
    public async Task<Session> StartAsync(HttpResponse response, Guid userId, CancellationToken cancellationToken)
    {
        var refreshToken = RefreshTokens.Generate();
        var expiresAt = DateTime.UtcNow + _refreshLifetime;
        var session = await _sessions.CreateAsync(userId, RefreshTokens.Hash(refreshToken), expiresAt, cancellationToken);
        var (accessToken, accessExpiresAt) = _issuer.Issue(userId, session.Id);
        AuthCookies.Set(response, accessToken, accessExpiresAt, refreshToken, expiresAt);
        return session;
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>Signs in with a username or email address and a password.</summary>
    /// <param name="request">The credentials.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the user; 400; 401 <c>invalid_credentials</c>.</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.SignIn)]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        request ??= new LoginRequest();
        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Identifier))
        {
            errors.Add("identifier", "Enter your username or email address.");
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add("password", "Enter your password.");
        }

        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var user = await _credentials.CheckAsync(request.Identifier, request.Password, cancellationToken);
        if (user == null)
        {
            return ProblemResult(WorkSiteProblems.InvalidCredentials());
        }

        await _sessionService.StartAsync(Response, user.Id, cancellationToken);
        return Ok(UserResponses.From(user));
    }
```

The frontend calls the generated function with the request model:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
            let result = api::auth::login(&LoginRequest { identifier: id_text, password: pw_text }).await;
```

**Watch for.** Sign-in is `[AllowAnonymous]` and rate-limited; a wrong
identifier or password gets the application's own `invalid_credentials` 401
WITH a body (see "Add an error code of the application's own" in
BLUEPRINTS-BackendContractAndClient.md).

### Let the frontend ask who is signed in

**Also seen in.** `samples/WorkSite/frontend/src/state/session.rs`

**When you want this.** When the page loads, the frontend needs to know
whether a session already exists, without any token readable by its code.

**The shape.** `GET /api/auth/me` with `[Authorize]` answers the public user,
or an empty 401. The frontend's shared client treats that 401 as "refresh
once and retry", so a page opened after the access token expired still finds
the session through the refresh cookie.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>The signed-in user.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the user; empty 401 when not signed in.</returns>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(CurrentUserId, cancellationToken);
        return user == null ? Unauthorized() : Ok(UserResponses.From(user));
    }
```

**Watch for.** A user deleted while signed in answers 401, the same as no
session.

### Mark the one action that renews an expired session

**Also seen in.** `samples/WorkSite/frontend/src/main.rs` and
`samples/WorkSite/frontend/src/state/session.rs` (the set-up call and its two
hooks)

**When you want this.** Any backend with something that needs sign-in. The
frontend's shared REST client and SignalR client renew an expired session by
themselves, once, and retry - they only need to know which action does it.

**The shape.** `[WireSessionRefresh]` on exactly one action: a POST anyone may
call, taking nothing, answering 401 with an empty body when the session
cannot be renewed. Its success body (here the user) is handed to the
frontend's `on_session_refreshed` hook.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>Exchanges the refresh cookie for new cookies.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the user; empty 401 when there is no valid refresh token.</returns>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [WireSessionRefresh]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var user = await _sessionService.RefreshAsync(HttpContext, cancellationToken);
        return user == null ? Unauthorized() : Ok(UserResponses.From(user));
    }
```

What the generator writes from it, the one set-up call the frontend makes
(generated code, shown for understanding):

```rust
// Adapted from CodeBrix.WebPlatform/samples/WorkSite/frontend/src/generated/mod.rs
/// Where an expired session is renewed: `WorkSite.Api.Controllers.AuthController.Refresh` (`[WireSessionRefresh]`).
pub const SESSION_REFRESH_PATH: &str = "/api/auth/refresh";

pub fn configure_platform(on_session_refreshed: impl Fn(UserResponse) + 'static, on_session_ended: impl Fn() + 'static) {
    codebrix_webplatform::configure(PlatformConfig {
        request_marker: Some(REQUEST_MARKER.to_string()),
        session_refresh_path: Some(SESSION_REFRESH_PATH.to_string()),
        on_session_refreshed: Some(codebrix_webplatform::setup::json_hook(on_session_refreshed)),
        on_session_ended: Some(Rc::new(on_session_ended)),
    });
}
```

**Watch for.**
- `Unauthorized()` (no body) is the right answer here; a body would make the
  frontend read it as a problem instead of "the session is gone".
- The refresh is rate-limited like sign-in (see "Rate-limit sign-in, register
  and refresh with the standard 429 body"). A 429 or a 503 (offline) answer to
  a refresh is a FAILED refresh, not a refused one: the frontend keeps the
  user signed in and the request fails with that error.
- Before anyone has signed in, the page's first `GET /api/auth/me` and the
  refresh both answer 401; the sample's MAINTAINER-README.txt lists those as
  expected in the browser console.

**See also.** AGENT-README.txt, `[WireSessionRefresh]` and SESSION REFRESH
OUTCOMES.

### Store only a hash of the refresh token and rotate it on every refresh

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Auth/RefreshTokenTests.cs`

**When you want this.** A long-lived refresh token is a password in all but
name: a stolen database must not yield usable tokens, and a stolen token that
is replayed after the real browser used it should end the session.

**The shape.** Tokens are 32 random bytes, base64url encoded; only their
SHA-256 hash is stored. A refresh presents the cookie, generates the next
token, and asks the repository to swap the hashes in one step. Anything but
"rotated" clears the cookies and answers 401, and presenting a token that was
already replaced revokes the whole session.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/RefreshTokens.cs
/// <summary>Creates refresh tokens and the SHA-256 hashes that are stored in their place.</summary>
public static class RefreshTokens
{
    /// <summary>The number of random bytes in a token.</summary>
    public const int TokenBytes = 32;

    /// <summary>A new random token, base64url encoded.</summary>
    /// <returns>The token.</returns>
    public static string Generate()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(TokenBytes))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>The SHA-256 hash of a token, the only form that is stored.</summary>
    /// <param name="token">The token.</param>
    /// <returns>The 32-byte hash.</returns>
    public static byte[] Hash(string token)
        => SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty));
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/SessionService.cs
/// <summary>
/// Starts, refreshes and ends sign-in sessions, keeping the session rows and the two cookies in
/// step. A refresh rotates the refresh token; presenting a token that was already replaced
/// revokes the whole session.
/// </summary>
public sealed class SessionService
{
    private readonly ISessionRepository _sessions;
    private readonly IUserRepository _users;
    private readonly AccessTokenIssuer _issuer;
    private readonly TimeSpan _refreshLifetime;

    /// <summary>Creates the service.</summary>
    /// <param name="sessions">The session store.</param>
    /// <param name="users">The user store.</param>
    /// <param name="issuer">Issues access tokens.</param>
    /// <param name="settings">The refresh token lifetime.</param>
    public SessionService(ISessionRepository sessions, IUserRepository users, AccessTokenIssuer issuer,
        WorkSiteSettings settings)
    {
        _sessions = sessions;
        _users = users;
        _issuer = issuer;
        _refreshLifetime = TimeSpan.FromDays(settings.Auth.RefreshTokenDays);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/SessionService.cs
    /// <summary>
    /// Exchanges the refresh cookie for new cookies. Returns the user, or null (with the cookies
    /// cleared) when there is no valid refresh token.
    /// </summary>
    /// <param name="context">The request and response.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The signed-in user, or null.</returns>
    public async Task<User> RefreshAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var presented = context.Request.Cookies[AuthCookies.RefreshCookie];
        if (string.IsNullOrEmpty(presented))
        {
            AuthCookies.Clear(context.Response);
            return null;
        }

        var refreshToken = RefreshTokens.Generate();
        var expiresAt = DateTime.UtcNow + _refreshLifetime;
        var result = await _sessions.RotateRefreshTokenAsync(RefreshTokens.Hash(presented), RefreshTokens.Hash(refreshToken),
            expiresAt, cancellationToken);
        if (result.Outcome != RefreshOutcome.Rotated)
        {
            AuthCookies.Clear(context.Response);
            return null;
        }

        var user = await _users.GetByIdAsync(result.Session.UserId, cancellationToken);
        if (user == null)
        {
            await _sessions.RevokeAsync(result.Session.Id, cancellationToken);
            AuthCookies.Clear(context.Response);
            return null;
        }

        var (accessToken, accessExpiresAt) = _issuer.Issue(user.Id, result.Session.Id);
        AuthCookies.Set(context.Response, accessToken, accessExpiresAt, refreshToken, expiresAt);
        return user;
    }
```

**Watch for.** A refresh issues a new access token for the SAME session id, so
the session stays revocable as one unit.

**See also.** "Rotate the refresh token in one UPDATE and catch a reused
token" (the repository's side of the swap).

### Rotate the refresh token in one UPDATE and catch a reused token

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/Auth/SessionService.cs`
(issues the tokens and sets the cookies)

**When you want this.** Sign-in sessions that last with a refresh token. A
database leak must not hand out working tokens, a token must be usable once,
and a stolen token used after the real client has refreshed should end the
whole session.

**The shape.** The `sessions` table stores the SHA-256 hash of the current
refresh token and of the one it replaced. Rotation is ONE UPDATE that
matches the presented hash on a live session and moves it to "previous", so
two refreshes racing with the same token cannot both succeed. If nothing
matched but the hash is some session's PREVIOUS token, the token was reused:
that session is revoked. The result says which (`Rotated`, `Reused`,
`Invalid`).

**Code.**

```sql
-- From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Migrations/0001_initial.sql
-- One row per sign-in. Only SHA-256 hashes of refresh tokens are stored, never the tokens.
CREATE TABLE sessions (
    id                           uuid        PRIMARY KEY,
    user_id                      uuid        NOT NULL REFERENCES users (id),
    refresh_token_hash           bytea       NOT NULL,
    previous_refresh_token_hash  bytea,
    created_at                   timestamptz NOT NULL DEFAULT now(),
    last_refreshed_at            timestamptz,
    expires_at                   timestamptz NOT NULL,
    revoked_at                   timestamptz
);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories/SessionRepository.cs
        //One statement, so two refreshes racing with the same token cannot both succeed.
        var rotated = await connection.QuerySingleOrDefaultAsync<Session>(
            "UPDATE sessions SET previous_refresh_token_hash = refresh_token_hash, " +
            "refresh_token_hash = @newHash, last_refreshed_at = @now, expires_at = @newExpiresAt " +
            "WHERE refresh_token_hash = @presentedHash AND revoked_at IS NULL AND expires_at > @now " +
            "RETURNING " + Columns,
            new { presentedHash, newHash, now, newExpiresAt = ToUtc(newExpiresAt) },
            cancellationToken: cancellationToken);
        if (rotated != null)
        {
            return new RefreshResult(RefreshOutcome.Rotated, rotated);
        }

        var replaced = await connection.QuerySingleOrDefaultAsync<Session>(
            "UPDATE sessions SET revoked_at = coalesce(revoked_at, @now) " +
            "WHERE previous_refresh_token_hash = @presentedHash RETURNING " + Columns,
            new { presentedHash, now }, cancellationToken: cancellationToken);
        return replaced != null
            ? new RefreshResult(RefreshOutcome.Reused, replaced)
            : new RefreshResult(RefreshOutcome.Invalid, null);
```

**Watch for.**
- `IsLiveAsync(sessionId, userId)` lets each authenticated request check
  that the session behind its access token has not been revoked (signed out
  elsewhere, password changed); `RevokeOtherSessionsAsync` ends every other
  session of the user.
- Times are stored in UTC; the repository converts any `DateTime` it is
  handed (`ToUtc`).
- The passwords themselves are ASP.NET Core Identity hashes computed by the
  caller; the repository never sees a password.

**See also.** "Store only a hash of the refresh token and rotate it on every
refresh" (the service that calls this); "Make a check-and-change safe under
concurrency in one statement" and "Store binary values as bytea and look them
up by value" in BLUEPRINTS-PostgreSqlDataAccess.md.

### Sign out at once, in every tab of the session

**Also seen in.** `samples/WorkSite/frontend/src/state/session.rs`

**When you want this.** Signing out must end the session on the server (so a
copied access token stops working at once), clear the cookies, never fail even
when already signed out, and sign out the other open tabs of the same
session.

**The shape.** The logout action is `[AllowAnonymous]` and answers 204. It
reads the session id before ending it, revokes the session named by the
access token and the one holding the refresh cookie, clears both cookies, then
tells the session's hub connections it ended.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/SessionService.cs
    /// <summary>
    /// Signs out: revokes the session named by the access token and the one holding the refresh
    /// cookie, and clears both cookies. Never fails, even when nobody is signed in.
    /// </summary>
    /// <param name="context">The request and response.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the session is revoked.</returns>
    public async Task EndAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var sessionId = context.User.GetSessionId();
        if (sessionId.HasValue)
        {
            await _sessions.RevokeAsync(sessionId.Value, cancellationToken);
        }

        var refreshToken = context.Request.Cookies[AuthCookies.RefreshCookie];
        if (!string.IsNullOrEmpty(refreshToken))
        {
            await _sessions.RevokeByRefreshTokenHashAsync(RefreshTokens.Hash(refreshToken), cancellationToken);
        }

        AuthCookies.Clear(context.Response);
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>Signs out: revokes the session and clears the cookies. Succeeds even when signed out.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var sessionId = User.GetSessionId();
        await _sessionService.EndAsync(HttpContext, cancellationToken);
        if (sessionId.HasValue)
        {
            await _sessionNotifier.SignedOutAsync(sessionId.Value);
        }

        return NoContent();
    }
```

**Watch for.**
- `[AllowAnonymous]` on logout means an expired access token cannot make
  sign-out fail; the refresh cookie still lets the server find and revoke the
  session.
- The access token is still checked against the session on every request
  (`JwtBearerConfigurator`), which is what makes the revocation immediate.

**See also.** "Tell exactly the connections of one sign-in session that it
ended" in BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md; "Sign out at
once and tell the server in
a task that outlives the page" (the frontend's side).

### Change the password and end every other session

**When you want this.** After a password change, every other browser signed in
as the user must be signed out, while the browser that made the change stays
signed in.

**The shape.** The action checks the current password with the credential
checker (a wrong one is a 400 under `currentPassword`, not a 401), stores the
new hash, revokes every session of the user except the current one, and tells
the hub connections of those sessions why they ended.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    /// <summary>Changes the signed-in user's password and signs out every other session.</summary>
    /// <param name="request">The current and new passwords.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 400 when the current password is wrong or the new one is not allowed.</returns>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        request ??= new ChangePasswordRequest();
        var errors = new ValidationErrors();
        if (string.IsNullOrEmpty(request.CurrentPassword))
        {
            errors.Add("currentPassword", "Enter your current password.");
        }

        InputRules.NewPassword(errors, "newPassword", request.NewPassword, _authSettings.MinimumPasswordLength,
            _authSettings.MaximumPasswordLength);
        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        var user = await _users.GetByIdAsync(CurrentUserId, cancellationToken);
        if (user == null)
        {
            return Unauthorized();
        }

        if (!await _credentials.CheckAsync(user, request.CurrentPassword, cancellationToken))
        {
            return Invalid("currentPassword", "The current password is incorrect.");
        }

        await _users.UpdatePasswordHashAsync(user.Id, _hasher.HashPassword(user, request.NewPassword), cancellationToken);
        var sessionId = User.GetSessionId();
        if (sessionId.HasValue)
        {
            await _sessions.RevokeOtherSessionsAsync(user.Id, sessionId.Value, cancellationToken);
            await _sessionNotifier.PasswordChangedAsync(user.Id, sessionId.Value);
        }

        return NoContent();
    }
```

**Watch for.** A wrong current password is a validation message on the form,
not an authentication failure: the user is signed in, and a 401 would make
the frontend try to renew the session.

### Rate-limit sign-in, register and refresh with the standard 429 body

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/RateLimitingTests.cs`
and `Infrastructure/RateLimitedApiFactory.cs`

**When you want this.** The anonymous routes that check passwords or mint
tokens need a limit per client, and a rejection must still be the platform's
error body so the frontend shows its sentence.

**The shape.** ASP.NET Core's rate limiter with three named policies, each a
fixed window partitioned by policy and remote address, with the numbers from
the settings (read per request). The rejection handler sets `Retry-After` from
the lease and writes `ApiProblems.RateLimited()` with `ApiProblemWriter`. Each
action opts in with `[EnableRateLimiting]`; the pipeline has
`UseRateLimiter()` after `UseRouting()`.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/RateLimitPolicies.cs
/// <summary>
/// Fixed-window limits on sign-in, register and refresh, counted per client address and route.
/// Rejections answer 429 with the contract's <c>rate_limited</c> body and a Retry-After header.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>The policy on <c>POST /api/auth/login</c>.</summary>
    public const string SignIn = "sign-in";

    /// <summary>The policy on <c>POST /api/auth/register</c>.</summary>
    public const string Register = "register";

    /// <summary>The policy on <c>POST /api/auth/refresh</c>.</summary>
    public const string Refresh = "refresh";

    /// <summary>Adds the three policies and the rejection handler.</summary>
    /// <param name="options">The rate limiter options.</param>
    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = OnRejectedAsync;
        options.AddPolicy(SignIn, context => Partition(context, SignIn));
        options.AddPolicy(Register, context => Partition(context, Register));
        options.AddPolicy(Refresh, context => Partition(context, Refresh));
    }
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/RateLimitPolicies.cs
    private static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await ApiProblemWriter.WriteAsync(context.HttpContext, ApiProblems.RateLimited());
    }
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/AuthController.cs
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Register)]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
```

**Watch for.**
- `QueueLimit = 0`: an over-limit request is refused at once, never queued.
- Other routes are not limited (the tests prove it).

**See also.** AGENT-README.txt, BACKEND API REFERENCE: THE ERROR BODIES (the
rate limiter example).

## Sign-in in the frontend

### Sign in and go on to where the user was heading

**Also seen in.** `src/pages/public/register.rs` (the same effect, to the
dashboard)

**When you want this.** The sign-in page: check the two fields, send them,
show the server's answer, and on success continue to the page the visitor was
sent away from (or `/app`).

**The shape.** The route gives the page its `next` query parameter;
`safe_next` turns it into a target inside the application or `/app`. An effect,
made reactive to the target with `use_reactive!`, navigates whenever the
session is `SignedIn` - so the page leaves both when a signed-in user opens it
and the moment the login answer calls `session::signed_in(user)`. The submit
handler never navigates itself.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
#[component]
pub fn SignIn(next: String) -> Element {
    let target = safe_next(&next).unwrap_or_else(|| "/app".to_string());

    // Already signed in (or just signed in): go on to the app.
    use_effect(use_reactive!(|target| {
        if matches!(*SESSION.read(), Session::SignedIn(_)) {
            navigator().replace(target);
        }
    }));
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/sign_in.rs
    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let id_text = identifier().trim().to_string();
        let pw_text = password();
        identifier_error.set(id_text.is_empty().then(|| "Enter your username or email address.".to_string()));
        password_error.set(pw_text.is_empty().then(|| "Enter your password.".to_string()));
        form_error.set(None);
        if id_text.is_empty() || pw_text.is_empty() {
            return;
        }
        busy.set(true);
        spawn(async move {
            let result = api::auth::login(&LoginRequest { identifier: id_text, password: pw_text }).await;
            busy.set(false);
            match result {
                Ok(user) => {
                    toast::success(format!("Welcome back, {}.", user.first_name));
                    session::signed_in(user);
                }
                Err(err) if err.is_offline() => {
                    // The backend is offline for maintenance (its app-offline.html is in place):
                    // nothing is wrong with what was typed, so say only that.
                    form_error.set(Some("WorkSite is down for maintenance. Please try again in a few minutes.".to_string()));
                }
                Err(err) => {
                    if err.code() == "invalid_credentials" {
                        password.set(String::new());
                    }
                    identifier_error.set(err.field("identifier"));
                    password_error.set(err.field("password"));
                    form_error.set(Some(err.form_message(&["identifier", "password"])));
                }
            }
        });
    };
```

**Watch for.**
- `err.is_offline()` is true when the backend answers 503 with the code
  `"offline"` (its offline file is in place): say only that the site is down
  for maintenance.
- `err.code() == "invalid_credentials"` clears the password field; the field
  errors still come from `err.field("identifier")` and `err.field("password")`.
- The server signs the user in by setting HttpOnly cookies; the page only
  stores the returned user in the session signal, which also tells SignalR.

**See also.** AGENT-README.txt "THE OFFLINE FILE"; "Accept a return path only
when it stays inside the application".

### Create an account and let the session effect take the user in

**Also seen in.** `src/pages/public/sign_in.rs`

**When you want this.** A registration form whose success signs the new user
in, and which a signed-in user should never see.

**The shape.** An effect replaces the route with the dashboard whenever the
session is `SignedIn`. The submit handler runs every local check, shows a
summary in the form alert when any fails, and otherwise sends the request; the
server signs the new user in and answers with the user, which the page passes
to `session::signed_in`. Server errors land on the fields by their contract
names.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/pages/public/register.rs
const FIELDS: [&str; 5] = ["firstName", "lastName", "email", "username", "password"];

#[component]
pub fn Register() -> Element {
    use_effect(|| {
        if matches!(*SESSION.read(), Session::SignedIn(_)) {
            navigator().replace(Route::Dashboard {});
        }
    });

    let first_name = use_signal(String::new);
    let last_name = use_signal(String::new);
    let email = use_signal(String::new);
    let username = use_signal(String::new);
    let password = use_signal(String::new);
    let confirm = use_signal(String::new);
    let mut busy = use_signal(|| false);
    let mut form_error = use_signal(|| None::<String>);
    let mut errors = use_signal(|| [None::<String>, None, None, None, None, None]);

    let submit = move |e: FormEvent| {
        e.prevent_default();
        if busy() {
            return;
        }
        let checks = [
            validate::required(&first_name(), "your first name", validate::NAME_MAX).err(),
            validate::required(&last_name(), "your last name", validate::NAME_MAX).err(),
            validate::email(&email()).err(),
            validate::username(&username()).err(),
            validate::password(&password()).err(),
            validate::password_confirmation(&password(), &confirm()).err(),
        ];
        let ok = checks.iter().all(Option::is_none);
        errors.set(checks);
        form_error.set(None);
        if !ok {
            form_error.set(Some("Check the highlighted fields.".to_string()));
            return;
        }
        let body = RegisterRequest {
            first_name: first_name().trim().to_string(),
            last_name: last_name().trim().to_string(),
            email: email().trim().to_string(),
            username: username().trim().to_string(),
            password: password(),
        };
        busy.set(true);
        spawn(async move {
            let result = api::auth::register(&body).await;
            busy.set(false);
            match result {
                Ok(user) => {
                    toast::success(format!("Welcome to WorkSite, {}.", user.first_name));
                    session::signed_in(user);
                }
                Err(err) => {
                    let mut next = [None, None, None, None, None, None];
                    for (slot, field) in next.iter_mut().zip(FIELDS) {
                        *slot = err.field(field);
                    }
                    errors.set(next);
                    form_error.set(Some(err.form_message(&FIELDS)));
                }
            }
        });
    };
```

### Send a signed-out visitor to sign-in and bring them back

**When you want this.** A visitor opens `/app/reports` while signed out, or the
session ends while they are there: they should land on the sign-in page and,
after signing in, come back to the same page.

**The shape.** The signed-in layout reads the session signal. An effect
replaces the route with `sign_in_path(&here)` whenever the session is
`SignedOut` and the current route is under `/app`. Until the redirect happens
the layout shows only a spinner, so no signed-in page renders for nobody. The
signed-in frame is a separate component mounted only while signed in.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
#[component]
pub fn AppShell() -> Element {
    // When the session is gone (never signed in, or it ended), go to sign-in and come back.
    use_effect(move || {
        if *SESSION.read() == Session::SignedOut {
            let here = history().current_route();
            if here.starts_with("/app") {
                navigator().replace(sign_in_path(&here));
            }
        }
    });

    match &*SESSION.read() {
        Session::SignedIn(user) => rsx! { SignedInShell { user: user.clone() } },
        _ => rsx! {
            div { class: "flex min-h-dvh items-center justify-center bg-slate-50", role: "status",
                Spinner { class: "size-6 text-indigo-600" }
                span { class: "sr-only", "Opening the sign-in page" }
            }
        },
    }
}
```

The return path is accepted only when it points inside `/app`:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/query.rs
//! The sign-in page's return path. (Query strings for API calls are built by the platform's
//! shared crate.) Pure logic.

use codebrix_webplatform::query::encode;

/// Accepts a return path only when it points inside the signed-in app (`/app` or `/app/...`),
/// so the sign-in page cannot be used to send someone to another site.
pub fn safe_next(next: &str) -> Option<String> {
    let next = next.trim();
    let inside_app = next == "/app" || next.starts_with("/app/");
    let suspicious = next.contains("//")
        || next.contains('\\')
        || next.contains("..")
        || next.contains('?')
        || next.contains('#')
        || next.chars().any(char::is_control);
    if inside_app && !suspicious {
        Some(next.to_string())
    } else {
        None
    }
}

/// The sign-in page, remembering where to return after signing in.
pub fn sign_in_path(next: &str) -> String {
    match safe_next(next) {
        Some(next) => format!("/sign-in?next={}", encode(&next)),
        None => "/sign-in".to_string(),
    }
}
```

**Watch for.**
- This is the frontend's half only; the backend refuses `/api` calls without a
  session regardless (see "Configure JwtBearer to read the access token from
  a cookie").
- `replace` rather than `push`, so Back does not return to the page that
  bounced.

**See also.** "Accept a return path only when it stays inside the
application" (the tests that list the refused paths).

### Accept a return path only when it stays inside the application

**Also seen in.** `samples/WorkSite/frontend/src/pages/public/sign_in.rs`

**When you want this.** A `?next=` parameter tells the sign-in page where to go
afterwards, and it must not become an open redirect to another site.

**The shape.** `safe_next` accepts only `/app` or `/app/...` with no `//`,
backslash, `..`, query, fragment or control character; anything else is
`None`. `sign_in_path` percent-encodes an accepted path with the shared crate's
`query::encode`. The tests list the attacks. The two functions themselves are
shown in "Send a signed-out visitor to sign-in and bring them back".

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/util/query.rs
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn safe_next_accepts_only_app_paths() {
        assert_eq!(safe_next("/app"), Some("/app".to_string()));
        assert_eq!(safe_next("/app/time"), Some("/app/time".to_string()));
        for bad in ["", "/", "/apples", "https://evil.example/app", "//evil.example", "/app//x", "/app/../x", "/app\\x", "/app?x=1", "app/time"] {
            assert_eq!(safe_next(bad), None, "{bad}");
        }
    }

    #[test]
    fn sign_in_path_encodes_the_return_path() {
        assert_eq!(sign_in_path("/app/reports"), "/sign-in?next=%2Fapp%2Freports");
        assert_eq!(sign_in_path("/elsewhere"), "/sign-in");
    }
}
```

### Sign out at once and tell the server in a task that outlives the page

**When you want this.** The user presses "Sign out": the page should change at
once, even if the server is slow, and the request must still complete after
the page that sent it has unmounted.

**The shape.** `sign_out` sets the session to `SignedOut` (which also closes the
hubs that need sign-in), replaces the current route with `/sign-in`, then sends
`logout()` from `spawn_forever`, a root task that is not dropped with the
component. The app shell's buttons call it from `onclick`.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
/// Signs out: forget the session here at once (which also closes the hubs that need sign-in),
/// go to the sign-in page, and tell the server (which never refuses) in a root task that
/// outlives the page the user is leaving. Must be called from inside the router (it navigates).
pub fn sign_out() {
    set(Session::SignedOut);
    navigator().replace("/sign-in");
    spawn_forever(async {
        let _ = api::auth::logout().await;
        toast::success("You have signed out.");
    });
}
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/layouts/app_shell.rs
                        button {
                            r#type: "button",
                            class: BTN_ICON,
                            "aria-label": "Sign out",
                            title: "Sign out",
                            onclick: move |_| session::sign_out(),
                            Icon { name: IconName::SignOut }
                        }
```

**Watch for.**
- It must be called from inside the router: it calls `navigator()`.
- Telling the SignalR client before the sign-out request is answered is fine: a
  hub that connects meanwhile waits for that request (AGENT-README.txt, THE
  SESSION COOKIES).

**See also.** "Sign out at once, in every tab of the session" (what the
`logout()` call does on the backend).

### Carry sign-in across applications with a cookie the API path receives

**When you want this.** A visitor signs in on one application of the site and
moves to another; the second must know who they are without asking them to
sign in again.

**The shape.** The API (`/api`) and the session cookie are the same for
every application, so the cookie a sign-in sets in one application is sent by
the others too. What each application SHOWS about the session is its own
code: after the full page load it starts from nothing and asks the backend
who is signed in. No sample has sign-in and several applications at once;
WorkSite (one application) shows both halves, which hold unchanged for
several.

**Code.**

The backend scopes its cookies to API paths, which every application's
requests share - whatever page address the application is served at:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/AuthCookies.cs
    /// <summary>The path of the access cookie.</summary>
    public const string AccessPath = "/api";

    /// <summary>The path of the refresh cookie.</summary>
    public const string RefreshPath = "/api/auth";
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Auth/AuthCookies.cs
    private static CookieOptions Options(string path, DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = path,
        Expires = expiresAt.HasValue ? new DateTimeOffset(expiresAt.Value, TimeSpan.Zero) : null,
        IsEssential = true,
    };
```

Each application's root component makes the set-up call (which carries the
session refresh) and asks once who is signed in:

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/main.rs
    // The platform's REST and SignalR clients, set up for this backend (its request marker and
    // session refresh are generated from it) with what WorkSite does when a session is renewed
    // or ends. On the first render, before any request.
    use_hook(|| generated::configure_platform(session::update_user, session::session_ended));
    use_hook(platform::prepare_document);
    // Ask once who is signed in; nothing else renders until the answer arrives.
    use_future(|| async { session::load().await });
```

```rust
// From CodeBrix.WebPlatform/samples/WorkSite/frontend/src/state/session.rs
/// Asks the server who is signed in (once, at startup).
pub async fn load() {
    match api::auth::me().await {
        Ok(user) => set(Session::SignedIn(user)),
        Err(_) => set(Session::SignedOut),
    }
}
```

**Watch for.**
- Every application of a split site with sign-in needs this start-up
  question and its own session state; the generated `configure_platform`
  takes the session hooks in each application (the same generated code is
  written into every one).
- A browser sends a cookie only to the paths it is scoped to: with the cookie
  on `/api`, keep the hubs under `/api` too (the platform's `/api/hubs`).
- A sign-out in one application does not reach another that is open in
  another tab until it next asks the backend (WorkSite tells its open pages
  through a session hub: `ended_elsewhere` in `state/session.rs`).
- The backend's sign-in rules (`[WireSessionRefresh]`, the request marker)
  are declared once and cover every application.

**See also.** AGENT-README.txt, SEVERAL FRONTEND APPLICATIONS (EVERYTHING IS
SHARED), THE ONE SET-UP CALL, DECLARING A HUB.

## Authorization on every record

### Scope every read and write to the signed-in user

**Also seen in.** `samples/WorkSite/backend/libs/WorkSite.DataAccess/Repositories`
(every method takes the user id);
`samples/WorkSite/backend/tests/WorkSite.Api.Tests/Scenarios/UserIsolationOverHttpScenario.cs`

**When you want this.** Several users share one database. A user must never
read, change or attach to another user's records, even by guessing an id.

**The shape.** The user id comes only from the access token (the base
controller's `CurrentUserId`), never from the request. Every repository call
takes it, so another user's record is simply "not found". An id in the body
that points at another record (a project's client) is looked up with the same
user id before it is used, and a 400 names the field when it is not the
user's.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ProjectsController.cs
    /// <summary>Creates a project.</summary>
    /// <param name="request">The project's values.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the project; 400; 409 when the client already has a project with that name.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(Project), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] ProjectRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var (input, errors) = Read(request, isArchived: false);
        if (!errors.HasErrors && await _clients.GetAsync(userId, input.ClientId, cancellationToken) == null)
        {
            errors.Add("clientId", UnknownClient);
        }

        if (errors.HasErrors)
        {
            return Invalid(errors);
        }

        try
        {
            var project = await _projects.CreateAsync(userId, input, cancellationToken);
            await _changes.NotifyAsync(userId, ChangedEntity.Project, ChangeKind.Created, project.Id);
            return Created($"/api/projects/{project.Id}", project);
        }
        catch (DuplicateValueException)
        {
            return ProblemResult(ApiProblems.Conflict(NameTaken, "name", NameTaken));
        }
        catch (ReferenceNotFoundException)
        {
            return Invalid("clientId", UnknownClient);
        }
    }
```

**Watch for.**
- Another user's record answers 404, not 403: the API does not confirm that
  the id exists.
- The data library's `ReferenceNotFoundException` covers the parent being
  deleted between the check and the insert.
- Hubs follow the same rule: `ProjectFeedHub.Join` and `TimerHub.Start` look
  the project up with the caller's user id (see "Join and leave SignalR groups
  with an ownership check" in
  BLUEPRINTS-LiveUpdates-MessagesGroupsAndStreams.md).

**See also.** "Write repositories over one data source, every query scoped to
the user" in BLUEPRINTS-PostgreSqlDataAccess.md.

## The request marker and the hub Origin check

### Declare the request marker even when nothing needs sign-in

**Also seen in.** `samples/WorkSite/backend/WorkSite.Api/WireDeclarations.cs`
(with sign-in)

**When you want this.** Your backend has no sign-in (every controller and hub
is `[AllowAnonymous]`), but it still has state-changing actions. The Backend
library's `X-Requested-With` check is on, so the backend must say which value
those requests carry, and the generated client must send it.

**The shape.** One assembly attribute in a file of its own,
`[assembly: WireRequestMarker("<value>")]`. The Backend library reads it back;
the generator writes it into every frontend as `REQUEST_MARKER` and the
set-up call configures the client with it. With no sign-in there is no
`[WireSessionRefresh]` action and nothing to renew.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/WireDeclarations.cs
using CodeBrix.WebPlatform.Core.Mapping;

//What this backend declares about itself for the generated frontend code: the value every
//state-changing request must carry in X-Requested-With. The platform's backend library reads it
//back from here, and the generated client code of every frontend application sends it.
[assembly: WireRequestMarker("ApplicationSplitter")]
```

**Watch for.**
- The browser checklist requires the one POST (admin's toggle) to carry the
  marker; the generated code sends it, so the frontend code does nothing
  special.

**See also.** "Write the same generated client into every frontend
application" in BLUEPRINTS-SplittingIntoSeveralApplications.md (the generated
`configure_platform`); "Declare the request marker once, in
WireDeclarations.cs" in BLUEPRINTS-BackendContractAndClient.md (the same
declaration, and what the build generates from it).

### Accept the dev server's origin for hubs in Development only

**When you want this.** Through the dx proxy, the browser's Origin is the dev
server's (http://localhost:8080) while the hub request reaches the backend;
the backend's hub-origin check refuses it. You want hubs to work under
`serve` without switching the check off.

**The shape.** `AddPlatformBackend`'s options carry `AdditionalHubOrigins`;
the backend adds the dev server's origin only when
`builder.Environment.IsDevelopment()`. `RequireHubOrigin` stays on.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs
    /// <summary>The origin of dx's development server (<c>serve</c>), whose pages use the hub through its proxy.</summary>
    public const string DevServerOrigin = "http://localhost:8080";
```

```csharp
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs
        builder.Services.AddPlatformBackend(options =>
        {
            options.ContentSecurityPolicy = ContentSecurityPolicy;
            if (builder.Environment.IsDevelopment())
            {
                // `serve sales`: the page comes from dx's development server, whose proxy
                // (frontends/sales/Dioxus.toml) passes /api on to this backend. The hub check
                // accepts only this site's own origin, so the dev server's is listed here - in
                // Development only, and with the check left on.
                options.AdditionalHubOrigins.Add(DevServerOrigin);
            }
        });
```

**Watch for.**
- Use the port dx actually serves on.
- The `run` command starts the backend with `--no-launch-profile`, so no
  launch profile sets the Development environment and the dev origin is not
  added there.

**See also.** AGENT-README.txt, BACKEND API REFERENCE: THE OPTIONS.

## The Content-Security-Policy and frontend code

### Send a Content-Security-Policy that lets WebAssembly compile and nothing more

**Also seen in.** `samples/ApplicationSplitter/backend/ApplicationSplitter.Api/Program.cs`
(the same policy, which also covers the pieces a split application loads
later); `samples/WorkSite/backend/WorkSite.Api/Configuration/SecuritySettings.cs`

**When you want this.** Every platform site should answer with a strict
Content-Security-Policy. The platform sends none unless you give one.

**The shape.** One constant on `Program`, handed to
`AddPlatformBackend` through `options.ContentSecurityPolicy`;
`UsePlatformBackend` puts it on every answer. Scripts, styles and
connections come from the site only; `'wasm-unsafe-eval'` is the only
relaxation, and it is what lets the browser compile WebAssembly - the main
file of each application and every piece a split application loads later.
WebGPU and Web Audio need nothing more, because the frontend draws and plays
from its own WebAssembly with no script of its own.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/SoundAndPicture/backend/SoundAndPicture.Api/Program.cs
    /// <summary>
    /// The Content-Security-Policy every answer carries. Scripts, styles and connections come from this site only;
    /// <c>'wasm-unsafe-eval'</c> is what lets a browser compile WebAssembly. WebGPU and Web Audio need nothing more:
    /// the frontend draws and plays from its own WebAssembly, with no script of its own.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; "
        + "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
```

**Watch for.**
- `style-src 'self'` forbids inline `style` attributes: the frontend styles
  everything with Tailwind classes (MAINTAINER-README.txt, THE RULES). Under
  this policy the ApplicationSplitter frontends draw their charts with stepped
  Tailwind classes (see "Draw charts with Tailwind classes instead of inline
  styles" in BLUEPRINTS-ComponentsAndForms.md), use no JavaScript of their
  own and no `eval`.
- Dioxus's `document::Title` runs script text and is refused: set the title
  with `browser::set_title` (see "Set the browser tab's title without
  document::Title").
- The policy must be one line, or `UsePlatformBackend` throws at start-up.
- Check the browser console for policy violations in every application of the
  site; ApplicationSplitter's browser checklist requires a console with none.

**See also.** "Set the Content-Security-Policy from the application's own
settings" (the same policy as an operator setting); AGENT-README.txt, BACKEND
API REFERENCE: THE OPTIONS (THE CONTENT-SECURITY-POLICY).

### Set the Content-Security-Policy from the application's own settings

**Also seen in.** `samples/WorkSite/backend/tests/WorkSite.Api.Tests/Security/SecurityHeadersTests.cs`
and `ProductionHeadersTests.cs`

**When you want this.** The Backend library sends the security headers, but
the Content-Security-Policy has no platform default: the application gives
it. You want it in configuration, so an operator can change it, with a safe
built-in fallback.

**The shape.** A settings class holds the policy a platform site needs as its
default constant; appsettings.json repeats it; loading fills the default when
the value is blank. After `AddPlatformBackend()`, the options pattern copies
the setting into `PlatformBackendOptions.ContentSecurityPolicy`, read when
the pipeline is built.

**Code.**

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/SecuritySettings.cs
namespace WorkSite.Api.Configuration;

/// <summary>Response security settings (configuration section <c>Security</c>).</summary>
public sealed class SecuritySettings
{
    /// <summary>The policy used when <c>Security__ContentSecurityPolicy</c> is not set.</summary>
    public const string DefaultContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>The Content-Security-Policy header sent with every response.</summary>
    public string ContentSecurityPolicy { get; set; } = DefaultContentSecurityPolicy;
}
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Startup/WorkSiteServices.cs
        services.AddPlatformBackend();
        //WorkSite's Content-Security-Policy is its own setting, read when the pipeline is built.
        services.AddOptions<PlatformBackendOptions>()
            .Configure<WorkSiteSettings>((options, settings) => options.ContentSecurityPolicy = settings.Security.ContentSecurityPolicy);
```

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Configuration/WorkSiteSettings.cs
        if (string.IsNullOrWhiteSpace(settings.Security.ContentSecurityPolicy))
        {
            settings.Security.ContentSecurityPolicy = SecuritySettings.DefaultContentSecurityPolicy;
        }
```

**Watch for.**
- `'wasm-unsafe-eval'` is what lets the browser compile the WebAssembly;
  nothing else of a platform frontend needs more. `style-src 'self'` with no
  `'unsafe-inline'` forbids inline style attributes, which is why the
  sample's frontend styles only with Tailwind classes.
- The value must be one line; `UsePlatformBackend` throws at start-up
  otherwise.
- The site's own font needs nothing extra: with no `font-src`,
  `default-src 'self'` allows it.

**See also.** AGENT-README.txt, BACKEND API REFERENCE: THE OPTIONS (THE
CONTENT-SECURITY-POLICY).

### Set the browser tab's title without document::Title

**Also seen in.** `samples/WorkSite/frontend/src/components/ui.rs`;
`samples/SoundAndPicture/frontend/src/web.rs` (`set_title`, a thin wrapper
over the same helper)

**When you want this.** Each page should set the tab title, under a
Content-Security-Policy that refuses script text.

**The shape.** A `PageTitle` component of the application's own calls
`codebrix_webplatform::browser::set_title` (which changes `document.title`
only when it differs) and renders nothing. Dioxus's own `document::Title` runs
script text, which the site's policy refuses. Each application appends its
own suffix.

**Code.**

```rust
// From CodeBrix.WebPlatform/samples/ApplicationSplitter/frontends/admin/src/components/ui.rs
/// Sets the browser tab's title through the platform's `browser::set_title` (Dioxus's own
/// `document::Title` runs script text, which the site's Content-Security-Policy refuses).
#[component]
pub fn PageTitle(title: String) -> Element {
    browser::set_title(&format!("{title} \u{00b7} Admin"));
    rsx! {}
}
```

**Watch for.**
- The initial title before the application starts comes from Dioxus.toml's
  `[web.app] title` through `{app_title}` in index.html.

## Private downloads

### Keep one user's generated file out of every cache

**When you want this.** Any download made of one user's data. The generated
`<name>_bytes` and `<name>_stream` functions fetch with the cache mode
"no-cache": the browser may keep the answer and revalidate it, and the
backend's `Cache-Control` decides. The AGENT-README's rule is that an action
answering one user's data answers `Cache-Control: no-store`.

**The shape.** The action sets `Cache-Control: no-store` on the response
before the body starts; a `File(...)` or `Content(...)` result keeps the
header. WorkSite's CSV export does it in one line:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Controllers/ReportsController.cs
        var rows = await _reports.GetExportRowsAsync(CurrentUserId, start, end, clientId, projectId, cancellationToken);
        Response.Headers.ContentDisposition = $"attachment; filename=\"{CsvExport.FileName(start, end)}\"";
        Response.Headers.CacheControl = "no-store";
        return Content(CsvExport.Build(rows), "text/csv; charset=utf-8");
```

With several downloads, a small static helper keeps the rule in one place: one
method sets `no-store`, and for a body the action writes itself a second one
also sets the media type and the `Content-Disposition` header in the form
`File(...)` uses.

```csharp
// Pattern
/// <summary>
/// The headers of a download that holds one user's own data: never stored by the browser or any
/// cache on the way (<c>Cache-Control: no-store</c>), and saved as a file under the given name.
/// </summary>
public static class PrivateDownload
{
    /// <summary>The Cache-Control value of every private download.</summary>
    public const string CacheControl = "no-store";

    /// <summary>Marks the response as not to be stored anywhere.</summary>
    /// <param name="response">The response, before its body starts.</param>
    public static void NoStore(HttpResponse response) => response.Headers.CacheControl = CacheControl;

    /// <summary>
    /// Sets the headers of a download whose body the action writes itself: the media type,
    /// <c>Content-Disposition: attachment</c> with the file name (plain and UTF-8 forms, as
    /// <c>File(bytes, type, name)</c> sends it) and <c>Cache-Control: no-store</c>.
    /// </summary>
    /// <param name="response">The response, before its body starts.</param>
    /// <param name="contentType">The media type.</param>
    /// <param name="fileName">The name the browser saves the file under.</param>
    public static void Attachment(HttpResponse response, string contentType, string fileName)
    {
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(fileName);
        response.ContentType = contentType;
        response.Headers.ContentDisposition = disposition.ToString();
        NoStore(response);
    }
}
```

```csharp
// Pattern
var bytes = await ReportWorkbook.BuildAsync(summary, rows, await OwnerAsync(cancellationToken), cancellationToken);
PrivateDownload.NoStore(Response);
return File(bytes, ReportWorkbook.ContentType, ReportWorkbook.FileName(start, end));
```

The tests check every download for the same three things:

```csharp
// Pattern
public static async Task<byte[]> ShouldBePrivateAttachmentAsync(this HttpResponseMessage response, string mediaType, string fileName)
{
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    response.Content.Headers.ContentType.MediaType.Should().Be(mediaType);
    response.Content.Headers.ContentDisposition.DispositionType.Should().Be("attachment");
    response.Content.Headers.ContentDisposition.FileName.Should().Be(fileName);
    response.Content.Headers.ContentDisposition.FileNameStar.Should().Be(fileName);
    response.Headers.CacheControl.NoStore.Should().BeTrue();
    return await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
}
```

**Watch for.**
- Compression of the backend's answers (`CompressResponses`) is off by
  default; the AGENT-README's THE RISK explains why answers that mix one user's
  data with text from the request must not be compressed as they are sent. The
  AGENT-README lists archives and PDF among the types `FileAnswers` never
  compresses by default, and the .xlsx media type is not in the default
  `CompressedFileTypes` either.
- The platform's security headers (`X-Content-Type-Options: nosniff`,
  `X-Frame-Options`, `Referrer-Policy`, the Content-Security-Policy) are added
  to every answer by the Backend library; the action adds only `no-store`.
- Give every download of one user's data the same header, however it is
  built; the test helper above makes forgetting it fail a test.

**See also.** "Export the signed-in user's data as a CSV download" in
BLUEPRINTS-BackendGeneratedDocuments.md; "Prove every generated download needs
sign-in and holds only the user's own data" in
BLUEPRINTS-Testing-DocumentsCachesAndContent.md.

### Keep text that looks like a formula as text in a workbook

**When you want this.** A workbook holds text users typed. The CSV export has to
prefix such text with an apostrophe because a spreadsheet would run `=SUM(A1)`
as a formula:

```csharp
// From CodeBrix.WebPlatform/samples/WorkSite/backend/WorkSite.Api/Infrastructure/CsvExport.cs
    /// <summary>A text field, made safe for spreadsheets and quoted when needed.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The field.</returns>
    internal static string Text(string value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            text = "'" + text;
        }
```

**The shape.** In a workbook built with the FreePPlus library the type travels
with the cell: a string assigned
to `Value` is stored as text and never evaluated; only the `Formula` property
makes a formula. So the description is assigned as it is, with no prefix, and
the user sees exactly what was typed.

```csharp
// Pattern
sheet.Cells[r, 8].Value = row.Description;
```

```csharp
// Pattern
entries.Cells[3, 8].Value.Should().Be("=SUM(A1)");
entries.Cells[3, 8].Formula.Should().BeEmpty();
```

**Watch for.** Setting `Value` on a cell that has a `Formula` clears the
formula, and the other way round; never build a `Formula` string from user
text. A test can type `=SUM(A1)` as an entry's description and check that it
reads back as that text with no formula, as the second block does.

**See also.** "Write CSV that a spreadsheet cannot run as a formula" in
BLUEPRINTS-BackendDataAndServices.md; BLUEPRINTS-BackendGeneratedDocuments.md
for building the workbook itself.
