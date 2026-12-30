// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Server.Authentication.OpenIddict;
using Cratis.Chronicle.Services;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.MongoDB.Security;
using Cratis.Chronicle.Storage.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Validation.AspNetCore;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;
using User = Cratis.Chronicle.Storage.Security.User;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Extension methods for adding authentication to the service collection.
/// </summary>
public static class ServiceCollectionExtensions
{
    const string MultiScheme = "MultiScheme";

    /// <summary>
    /// Adds Chronicle authentication services.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="chronicleOptions">The Chronicle options.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown if an encryption certificate is not configured in production.</exception>
    public static IServiceCollection AddChronicleAuthentication(this IServiceCollection services, Configuration.ChronicleOptions chronicleOptions)
    {
        var isSqlStorage = string.Equals(chronicleOptions.Storage.Type, StorageType.Sqlite, StringComparison.OrdinalIgnoreCase)
            || string.Equals(chronicleOptions.Storage.Type, StorageType.MsSql, StringComparison.OrdinalIgnoreCase)
            || string.Equals(chronicleOptions.Storage.Type, StorageType.PostgreSql, StringComparison.OrdinalIgnoreCase);
        var isInMemoryStorage = string.Equals(chronicleOptions.Storage.Type, StorageType.InMemory, StringComparison.OrdinalIgnoreCase);

        // SQL and in-memory back users through the system storage; MongoDB uses its own user storage.
        if (isSqlStorage || isInMemoryStorage)
            services.AddSingleton(sp => sp.GetRequiredService<ISystemStorage>().Users);
        else
            services.AddSingleton<IUserStorage, UserStorage>();
        services.AddSingleton<IUserStore<User>, UserStore>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

        // The ring is resolved once, here, because Data Protection and OpenIddict are configured while the
        // service collection is still being built. Registering that same instance is what makes the rotation
        // diagnostic report the certificates those two were actually handed, rather than a second reading of
        // the same configuration.
        var encryptionCertificateRing = EncryptionCertificateRing.From(chronicleOptions);
        services.AddSingleton<IEncryptionCertificateRing>(encryptionCertificateRing);

        // Configure Data Protection with Chronicle's shared storage so every node uses the same authentication key ring.
        var dataProtectionBuilder = services.AddChronicleDataProtection();

        // New keys are protected with the active certificate; every certificate in the ring can unprotect,
        // so keys written before a rotation stay readable through it. The active certificate is passed to
        // both calls deliberately - the decryption set is stated in full rather than relying on
        // ProtectKeysWithCertificate to also register it.
        if (encryptionCertificateRing.IsConfigured)
        {
            dataProtectionBuilder
                .ProtectKeysWithCertificate(encryptionCertificateRing.Active.Certificate)
                .UnprotectKeysWithAnyCertificate([.. encryptionCertificateRing.All.Select(_ => _.Certificate)]);
        }

        // Everything from here on exists to authenticate callers. With authentication off there is nothing to
        // authenticate them against, so the token authority, the identity stack and the schemes are all skipped
        // and the fallback policy lets every request through. Data Protection above stays either way - webhook
        // secret encryption depends on it and has nothing to do with authentication.
        services.AddAdministratorAuthorizationHandlers();

        if (!chronicleOptions.Authentication.Enabled)
        {
            services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                    .RequireAssertion(_ => true)
                    .Build())
                .AddAdministratorPolicies();
            services.AddArcAnonymousAspNetAuthorizationPolicy(WellKnownAuthorizationPolicies.Administrator);
            services.AddArcAnonymousAspNetAuthorizationPolicy(WellKnownAuthorizationPolicies.AdministratorOperations);
            services.AddArcAnonymousAspNetAuthorizationPolicy(WellKnownAuthorizationPolicies.FederationEnrollment);
            services.AddArcAnonymousAspNetAuthorizationPolicy(WellKnownAuthorizationPolicies.FederationManagement);

            // The sign-in controllers need the Identity stack skipped above, so they are left out of MVC rather
            // than mapped and failing with a 500 when activated. Their routes answer 404, like the Identity API.
            services.AddMvcCore().ConfigureApplicationPartManager(manager =>
                manager.FeatureProviders.Add(new AuthenticationDisabledControllerFeatureProvider()));

            return services;
        }

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CookieAntiforgeryMiddleware.HeaderName;
            options.Cookie.Name = "Chronicle.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        // Add ASP.NET Identity
        services.AddChronicleIdentity();

        services.TryAddSingleton<RefusalLogThrottle>();
        services.TryAddSingleton<AuthenticationRefusals>();

        // Add OpenIdDict if OAuth Authority feature is enabled
        services.AddOpenIddictIfEnabled(chronicleOptions, encryptionCertificateRing);

        var bearerScheme = chronicleOptions.Authentication.UseInternalAuthority ? OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme : JwtBearerDefaults.AuthenticationScheme;
        var authentication = chronicleOptions.Authentication;

        // The internal authority registers its bearer handler only when the OAuth Authority feature is on. Without that
        // handler no bearer credential is validated, so an Identity ticket is not considered either.
        var hasBearerHandler = !authentication.UseInternalAuthority || chronicleOptions.Features.OAuthAuthority;

        // With a trusted proxy authenticating HTTP callers, the Workbench's own password sign-in is not offered.
        // The token endpoint stays: gRPC clients still exchange their client credentials there.
        if (authentication.Http.IsTrustedProxy)
        {
            services.AddSingleton(new TrustedProxyPeers(chronicleOptions));
            services.AddMvcCore().ConfigureApplicationPartManager(manager =>
                manager.FeatureProviders.Add(new TrustedProxyControllerFeatureProvider()));
        }

        // Use a policy scheme that tries cookie first, then bearer token
        var authBuilder = services.AddAuthentication(options =>
        {
            options.DefaultScheme = MultiScheme;
            options.DefaultChallengeScheme = bearerScheme;
        })
        .AddPolicyScheme(MultiScheme, "Cookie or Bearer", options =>
        {
            options.ForwardDefaultSelector = context =>
            {
                // Explicit bearer credentials take precedence over an ambient browser cookie.
                var authorization = context.Request.Headers.Authorization.ToString();
                if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    return hasBearerHandler && IdentityBearerTicket.Applies(context, authorization, MultiScheme)
                        ? IdentityConstants.BearerScheme
                        : bearerScheme;
                }

                // A trusted proxy's identity headers, on an HTTP request. The handler still checks that the peer is a
                // trusted proxy and fails the request otherwise, rather than falling through to another scheme.
                if (TrustedProxyAuthenticationHandler.Applies(context.Request, authentication))
                {
                    return TrustedProxyAuthenticationHandler.SchemeName;
                }

                // Otherwise, if there's a cookie, use cookie authentication. Behind a trusted proxy Chronicle issues no
                // cookies of its own, so one left over from password sign-in must not let a user around the proxy.
                if (!authentication.Http.IsTrustedProxy && context.Request.Cookies.ContainsKey(CookieAntiforgeryMiddleware.AuthenticationCookieName))
                {
                    return IdentityConstants.ApplicationScheme;
                }

                // Otherwise use bearer token authentication
                return bearerScheme;
            };
        });

        if (!chronicleOptions.Authentication.UseInternalAuthority)
        {
            authBuilder.AddJwtBearer(options =>
            {
                options.Authority = chronicleOptions.Authentication.Authority;
                options.Audience = chronicleOptions.Authentication.Audience;
                options.RequireHttpsMetadata = chronicleOptions.Authentication.RequireHttpsMetadata;
                options.TokenValidationParameters.AuthenticationType = ExternalAuthority.AuthenticationType;
            });
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, ChainRefusalLogging);
        }

        // MapIdentityApi's login/refresh endpoints also support ASP.NET Identity's protected bearer tickets.
        // Keep that scheme distinct from OAuth JWT validation; both are validated by their own handler.
        authBuilder.AddBearerToken(IdentityConstants.BearerScheme);

        if (authentication.Http.IsTrustedProxy)
        {
            // This handler has no challenge of its own; a refused caller still gets a WWW-Authenticate header.
            authBuilder.AddScheme<AuthenticationSchemeOptions, TrustedProxyAuthenticationHandler>(TrustedProxyAuthenticationHandler.SchemeName, options =>
                options.ForwardChallenge = IdentityConstants.BearerScheme);
        }

        // Add cookie authentication for Identity API endpoints
        authBuilder.AddCookie(IdentityConstants.ApplicationScheme, options =>
        {
            options.Cookie.Name = CookieAntiforgeryMiddleware.AuthenticationCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.TryAdd(HeaderNames.WWWAuthenticate, "Bearer");
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // Add claims transformation to include Chronicle-specific claims
        services.AddScoped<IClaimsTransformation, ChronicleClaimsTransformation>();

        services.AddAuthorizationBuilder()
            .AddAdministratorPolicies(MultiScheme)

            // Require authentication for all endpoints except those with [AllowAnonymous]
            // This applies zero-trust security across all gRPC services and HTTP endpoints
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(MultiScheme)
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }

    static void ChainRefusalLogging(JwtBearerOptions options)
    {
        options.Events ??= new JwtBearerEvents();
        var previous = options.Events.OnChallenge;
        options.Events.OnChallenge = async context =>
        {
            var failure = context.AuthenticateFailure;
            try
            {
                context.HttpContext.RequestServices.GetRequiredService<AuthenticationRefusals>()
                    .Record(context.HttpContext, ClassifyRefusal(failure), failure?.GetType().Name ?? "none");
            }
            catch
            {
                // A diagnostic must not prevent the challenge from completing.
            }

            await previous(context);
        };
    }

    static AuthenticationRefusalReason ClassifyRefusal(Exception? failure) => failure switch
    {
        null => AuthenticationRefusalReason.TokenMissing,
        SecurityTokenExpiredException => AuthenticationRefusalReason.TokenExpired,
        _ when IsAuthorityUnreachable(failure) => AuthenticationRefusalReason.AuthorityUnreachable,
        SecurityTokenException => AuthenticationRefusalReason.TokenInvalid,
        _ => AuthenticationRefusalReason.Unclassified
    };

    static bool IsAuthorityUnreachable(Exception failure)
    {
        for (var current = failure; current is not null; current = current.InnerException)
        {
            // Only transport failures; a cancellation can also be a caller hanging up, which says nothing about the authority.
            if (current is IOException or HttpRequestException)
            {
                return true;
            }
        }

        return false;
    }

    static void AddAdministratorAuthorizationHandlers(this IServiceCollection services)
    {
        services.AddChronicleAdministratorAuthorization();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<Configuration.ChronicleOptions>, ExternalAdministratorClaimValidation>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<Configuration.ChronicleOptions>, ExternalApplicationClaimValidation>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<Configuration.ChronicleOptions>, EventStoreAccessConfigurationValidation>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<Configuration.ChronicleOptions>, TrustedProxyAuthenticationValidation>());
        services.AddHostedService<AdministratorPolicyStartupWarning>();

        // Reads the grants the startup task loaded: given once the silo is active, never from a hosted service (#4040).
        services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>, StoreEntitlementsStartupNotice>();
    }

    static AuthorizationBuilder AddAdministratorPolicies(this AuthorizationBuilder builder, params string[] authenticationSchemes) => builder
        .AddPolicy(WellKnownAuthorizationPolicies.Administrator, policy => AdministratorPolicy(policy, authenticationSchemes).AddRequirements(new AdministratorRequirement()))
        .AddPolicy(WellKnownAuthorizationPolicies.AdministratorOperations, policy => AdministratorPolicy(policy, authenticationSchemes).AddRequirements(new SystemStoreOperationRequirement()))
        .AddPolicy(WellKnownAuthorizationPolicies.FederationEnrollment, policy => AdministratorPolicy(policy, authenticationSchemes).AddRequirements(new FederationEnrollmentRequirement()))
        .AddPolicy(WellKnownAuthorizationPolicies.FederationManagement, policy => AdministratorPolicy(policy, authenticationSchemes).AddRequirements(new FederationManagementRequirement()));

    /// <summary>
    /// Shapes an administrator policy. With authentication disabled there are no schemes and the handlers decide alone;
    /// with it enabled, the policy authenticates through the fallback policy's schemes and requires an authenticated caller.
    /// </summary>
    /// <param name="policy">The policy being built.</param>
    /// <param name="authenticationSchemes">The authentication schemes, empty when authentication is disabled.</param>
    /// <returns>The policy builder.</returns>
    static AuthorizationPolicyBuilder AdministratorPolicy(AuthorizationPolicyBuilder policy, string[] authenticationSchemes) =>
        authenticationSchemes.Length == 0 ? policy : policy.AddAuthenticationSchemes(authenticationSchemes).RequireAuthenticatedUser();

    static void AddChronicleIdentity(this IServiceCollection services) =>
        services.AddPasswordSignInThrottling().AddIdentityCore<User>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequiredLength = PasswordPolicy.MinimumLength;
                options.User.RequireUniqueEmail = false;
            })
            .AddUserStore<UserStore>()
            .AddClaimsPrincipalFactory<ChronicleUserClaimsPrincipalFactory>()
            .AddSignInManager<ChronicleSignInManager>()
            .AddDefaultTokenProviders()
            .AddApiEndpoints();

    static IServiceCollection AddPasswordSignInThrottling(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services.AddSingleton<ISignInThrottle, SignInThrottle>();
    }
}
