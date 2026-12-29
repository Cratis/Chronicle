// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Server.Authentication.Controllers;
using Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals.given;
using Cratis.Chronicle.Server.Authentication.OpenIddict;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Server.DataProtection;
using User = Cratis.Chronicle.Storage.Security.User;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions.given;

public class a_kernel_authentication_pipeline : chronicle_authentication_services
{
    protected const string UserId = "5ad0826e-8a99-4488-bd94-f993be0f0956";
    protected const string ProxyUser = "proxied-user";
    const string Username = "operator";
    const string Email = "operator@example.test";
    const string Password = "test-password-only";
    const string ProxySecret = "test-proxy-secret-only";
    const string Operation = "/operation";
    const string AdministratorOperation = "/administrator-operation";
    protected const string ManageInfo = "/identity/manage/info";
    protected const string DefaultPolicyOperation = "/default-policy-operation";
    protected const string UnmappedRoute = "/unmapped";
    static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public enum Caller
    {
        Anonymous = 0,
        GarbageBearer = 1,
        AccessToken = 2,
        JwtAccessToken = 3,
        ExpiredAccessToken = 4,
        AlteredAccessToken = 5,
        IdentityTicket = 6,
        ExpiredIdentityTicket = 7,
        AlteredIdentityTicket = 8,
        TruncatedIdentityTicket = 9,
        LongBearer = 10,
        ForeignIdentityTicket = 11,
        IdentityRefreshToken = 12,
        Cookie = 13,
        StaleCookie = 14,
        CookieWithBadBearer = 15,
        NonAdministratorCookie = 16,
        NonAdministratorToken = 17,
        ExternalJwt = 18,
        ForeignJwt = 19,
        ExternalIdentityTicket = 20,
        Proxy = 21,
        ProxyWithBadBearer = 22,
        ProxyWithLeftoverCookie = 23,
        UnreadableIdentityTicket = 24,
        UnverifiedProxy = 25,
        IdentityTicketWithoutAuthority = 26,
        ExpiredIdentityTicketWithoutAuthority = 27,
        AlteredIdentityTicketWithoutAuthority = 28,
        IdentityTicketWithFaultedPolicyLookup = 29,
        IdentityTicketWithUnfinishedPolicyLookup = 30,
        NonAdministratorIdentityTicket = 31
    }

    protected async Task<Outcome> Call(Caller caller, string? route = null)
    {
        var external = caller is Caller.ExternalJwt or Caller.ForeignJwt or Caller.ExternalIdentityTicket;
        var proxy = caller is Caller.Proxy or Caller.ProxyWithBadBearer or Caller.ProxyWithLeftoverCookie or Caller.UnverifiedProxy;
        await using var app = await StartHost(external, proxy, caller);
        using var client = ClientFor(app);
        var path = route ?? (caller is Caller.NonAdministratorCookie or Caller.NonAdministratorToken or Caller.NonAdministratorIdentityTicket ? AdministratorOperation : Operation);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var token = await BearerFor(caller, app.Services, client);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (caller is Caller.Cookie or Caller.StaleCookie or Caller.CookieWithBadBearer or Caller.NonAdministratorCookie)
        {
            request.Headers.Add("Cookie", await SignInWithCookie(client));
        }
        else if (caller is Caller.ProxyWithLeftoverCookie)
        {
            request.Headers.Add("Cookie", ProxyLeftoverCookie(app.Services));
        }

        if (caller is Caller.Proxy or Caller.ProxyWithBadBearer or Caller.UnverifiedProxy)
        {
            request.Headers.Add("X-Forwarded-User", ProxyUser);
        }
        if (caller is Caller.Proxy or Caller.ProxyWithBadBearer)
        {
            request.Headers.Add("X-Chronicle-Proxy-Secret", ProxySecret);
        }

        using var response = await client.SendAsync(request, Cancellation);
        var ran = response.Headers.Contains("X-Operation-Ran");
        var subject = ran ? await response.Content.ReadFromJsonAsync<string>(Cancellation) : null;
        var headers = response.Headers.NonValidated;
        var challenges = headers.TryGetValues("WWW-Authenticate", out var values) ? string.Join('\n', values) : string.Empty;
        return new(response.StatusCode, headers.Contains("Location"), challenges, ran, subject);
    }

    async Task<WebApplication> StartHost(bool external, bool proxy, Caller caller)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var http = proxy
            ? new HttpAuthentication { Mode = HttpAuthenticationMode.TrustedProxy, TrustedProxy = new() { SharedSecret = ProxySecret } }
            : null;
        var (grains, _, storage, options) = RegisterAuthentication(builder.Services, new(true, !external, null, http, !WithoutAuthority(caller)), new());
        grains.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(Substitute.For<IEventSequence>());
        var user = new User
        {
            Id = Guid.Parse(UserId),
            Username = Username,
            Email = Email,
            SecurityStamp = Guid.NewGuid().ToString(),
            HasLoggedIn = true
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        storage.Users.GetByUsername(Username).Returns(user);
        storage.Users.GetByEmail(Email).Returns(user);
        storage.Users.GetById(user.Id).Returns(user);
        builder.Services.AddSingleton(Options.Create(options));
        builder.Services.AddSingleton(Substitute.For<IAdministratorPrivileges>());
        builder.Services.AddControllers().AddApplicationPart(typeof(AuthorizationController).Assembly);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        if (external)
        {
            builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, an_external_authority.UseLocalAuthority);
        }
        if (caller == Caller.JwtAccessToken)
        {
            builder.Services.Configure<OpenIddictServerDataProtectionOptions>(options => options.PreferDefaultAccessTokenFormat = true);
        }
        if (caller == Caller.ExpiredIdentityTicket)
        {
            builder.Services.Configure<BearerTokenOptions>(IdentityConstants.BearerScheme, options => options.BearerTokenExpiration = TimeSpan.FromMinutes(-1));
        }
        if (caller == Caller.StaleCookie)
        {
            builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options => options.ExpireTimeSpan = TimeSpan.FromMinutes(-1));
        }
        if (caller == Caller.UnreadableIdentityTicket)
        {
            builder.Services.PostConfigure<BearerTokenOptions>(IdentityConstants.BearerScheme, options =>
            {
                var format = options.BearerTokenProtector;
                var failingReader = Substitute.For<ISecureDataFormat<AuthenticationTicket>>();
                failingReader.Protect(Arg.Any<AuthenticationTicket>()).Returns(call => format.Protect(call.Arg<AuthenticationTicket>()));
                failingReader.Unprotect(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("Ticket reader unavailable."));
                options.BearerTokenProtector = failingReader;
            });
        }

        if (caller == Caller.IdentityTicketWithFaultedPolicyLookup)
        {
            UsePolicyLookupDuringRequests(builder.Services, Task.FromException<AuthorizationPolicy?>(new InvalidOperationException("Policy lookup unavailable.")));
        }
        if (caller == Caller.IdentityTicketWithUnfinishedPolicyLookup)
        {
            UsePolicyLookupDuringRequests(builder.Services, new TaskCompletionSource<AuthorizationPolicy?>().Task);
        }

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<CookieAntiforgeryMiddleware>();
        if (!proxy) IdentityEndpointAuthorization.Apply(app.MapGroup("/identity").MapIdentityApi<User>());
        app.MapControllers();
        app.MapGet(Operation, RunOperation);
        app.MapGet(DefaultPolicyOperation, RunOperation).RequireAuthorization();
        app.MapGet(AdministratorOperation, RunOperation).RequireAuthorization(WellKnownAuthorizationPolicies.Administrator);
        await app.StartAsync(Cancellation);
        return app;
    }

    async Task<string?> BearerFor(Caller caller, IServiceProvider services, HttpClient client) => caller switch
    {
        Caller.GarbageBearer or Caller.CookieWithBadBearer or Caller.ProxyWithBadBearer => "not-a-token",
        Caller.AccessToken or Caller.JwtAccessToken or Caller.NonAdministratorToken => await ExchangeAccessToken(client),
        Caller.ExpiredAccessToken => await an_internal_authority.IssueToken(services, UserId, WellKnownAudiences.Chronicle, TimeSpan.FromMinutes(-10)),
        Caller.AlteredAccessToken => Alter(await ExchangeAccessToken(client)),
        Caller.IdentityTicket or Caller.ExpiredIdentityTicket or Caller.ExternalIdentityTicket or Caller.UnreadableIdentityTicket => await SignInWithTicket(client),
        Caller.IdentityTicketWithFaultedPolicyLookup or Caller.IdentityTicketWithUnfinishedPolicyLookup or Caller.NonAdministratorIdentityTicket => await SignInWithTicket(client),
        Caller.AlteredIdentityTicket => Alter(await SignInWithTicket(client)),
        Caller.TruncatedIdentityTicket => (await SignInWithTicket(client))[..64],
        Caller.LongBearer => new string('x', 16 * 1024),
        Caller.ForeignIdentityTicket => await SignInWithAnotherKeyRing(),
        Caller.IdentityRefreshToken => await SignInWithTicket(client, "refreshToken"),
        Caller.IdentityTicketWithoutAuthority => CreateIdentityTicket(services, TimeSpan.FromHours(1)),
        Caller.ExpiredIdentityTicketWithoutAuthority => CreateIdentityTicket(services, TimeSpan.FromMinutes(-1)),
        Caller.AlteredIdentityTicketWithoutAuthority => Alter(CreateIdentityTicket(services, TimeSpan.FromHours(1))),
        Caller.ExternalJwt => an_external_authority.IssueToken(TimeSpan.FromHours(1)),
        Caller.ForeignJwt => an_external_authority.IssueToken(TimeSpan.FromHours(1), "https://foreign.example"),
        _ => null
    };

    static void UsePolicyLookupDuringRequests(IServiceCollection services, Task<AuthorizationPolicy?> lookup) =>
        services.AddHttpContextAccessor().AddTransient<IAuthorizationPolicyProvider>(provider =>
        {
            // The authorization middleware gets its provider while the pipeline is built and keeps the real one, so only the
            // lookup that chooses the authentication scheme is affected.
            if (provider.GetRequiredService<IHttpContextAccessor>().HttpContext is null)
            {
                return ActivatorUtilities.CreateInstance<DefaultAuthorizationPolicyProvider>(provider);
            }

            var policies = Substitute.For<IAuthorizationPolicyProvider>();
            policies.GetFallbackPolicyAsync().Returns(lookup);
            return policies;
        });

    static bool WithoutAuthority(Caller caller) =>
        caller is Caller.IdentityTicketWithoutAuthority or Caller.ExpiredIdentityTicketWithoutAuthority or Caller.AlteredIdentityTicketWithoutAuthority;

    static string CreateIdentityTicket(IServiceProvider services, TimeSpan lifetime)
    {
        var scheme = IdentityConstants.BearerScheme;
        var format = services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(scheme).BearerTokenProtector;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", UserId)], scheme));
        var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.Add(lifetime) };
        return format.Protect(new AuthenticationTicket(principal, properties, scheme));
    }

    async Task<string> SignInWithAnotherKeyRing()
    {
        await using var issuer = await StartHost(external: true, proxy: false, Caller.IdentityTicket);
        using var client = ClientFor(issuer);
        return await SignInWithTicket(client);
    }

    static HttpClient ClientFor(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost:35000/");
        return client;
    }

    static async Task<string> ExchangeAccessToken(HttpClient client)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = Username,
            ["password"] = Password
        });
        using var response = await client.PostAsync("/connect/token", form, Cancellation);
        return await ReadToken(response, "access_token");
    }

    static async Task<string> SignInWithTicket(HttpClient client, string token = "accessToken")
    {
        using var response = await client.PostAsJsonAsync("/identity/login", new { email = Username, password = Password }, Cancellation);
        return await ReadToken(response, token);
    }

    static async Task<string> SignInWithCookie(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/identity/login?useCookies=true", new { email = Username, password = Password }, Cancellation);
        response.EnsureSuccessStatusCode();
        return response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith($"{CookieAntiforgeryMiddleware.AuthenticationCookieName}=", StringComparison.Ordinal)).Split(';')[0];
    }

    static string ProxyLeftoverCookie(IServiceProvider services)
    {
        var scheme = IdentityConstants.ApplicationScheme;
        var format = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme).TicketDataFormat;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId)], scheme));
        var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) };
        return $"{CookieAntiforgeryMiddleware.AuthenticationCookieName}={format.Protect(new AuthenticationTicket(principal, properties, scheme))}";
    }

    static async Task<string> ReadToken(HttpResponseMessage response, string property)
    {
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation));
        return json.RootElement.GetProperty(property).GetString()!;
    }

    static string Alter(string token)
    {
        var index = token.Length / 2;
        var replacement = token[index] == 'A' ? 'B' : 'A';
        return token[..index] + replacement + token[(index + 1)..];
    }

    static Ok<string> RunOperation(HttpContext context)
    {
        context.Response.Headers.Append("X-Operation-Ran", "true");
        return TypedResults.Ok(context.User.FindFirstValue("sub") ?? string.Empty);
    }

    protected sealed record Outcome(HttpStatusCode Status, bool HasLocation, string Challenges, bool OperationRan, string? Subject);
}
