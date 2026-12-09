// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Security;

/// <summary>
/// Decides explicit store access locally and administrator capabilities authoritatively.
/// </summary>
/// <param name="options">The server configuration.</param>
/// <param name="logger">The logger.</param>
/// <param name="cache">The local silo's explicit grant snapshot.</param>
/// <param name="httpContextAccessor">The current HTTP caller, if any.</param>
[Singleton]
public class AuthorizationDecisions(
    IOptions<ChronicleOptions> options,
    ILogger<AuthorizationDecisions> logger,
    IStoreEntitlementsCache? cache = null,
    IHttpContextAccessor? httpContextAccessor = null) : IAuthorizationDecisions
{
    static readonly HashSet<string> _internalClientClaims = ["name"];
    static StoreDecisionInputs? _fallbackInputs;

    /// <summary>Gets immutable inputs for the current snapshot.</summary>
    internal StoreDecisionInputs Inputs => cache?.Snapshot.Inputs ?? LazyInitializer.EnsureInitialized(ref _fallbackInputs);

    /// <inheritdoc/>
    public Task<AuthorizationDecision> Decide(ClaimsPrincipal? principal, Capability capability, AuthorizationScope scope) =>
        Decide(principal, capability, scope, httpContextAccessor?.HttpContext?.RequestServices);

    /// <summary>Decides using the caller's provider without retaining its services.</summary>
    /// <param name="principal">The caller.</param>
    /// <param name="capability">The capability.</param>
    /// <param name="scope">The authorization scope.</param>
    /// <param name="services">The caller's provider, or null when unavailable.</param>
    /// <returns>The decision.</returns>
    [SuppressMessage("Roslynator", "RCS1229:Use async/await when necessary", Justification = "Ordinary store decisions must complete synchronously; the cold administrator branch handles its asynchronous failures.")]
    internal Task<AuthorizationDecision> Decide(ClaimsPrincipal? principal, Capability capability, AuthorizationScope scope, IServiceProvider? services)
    {
        try
        {
            if (!IsKnown(capability)) return Deny(AuthorizationReason.UnknownCapability, capability, scope);
            if (IsUnenrolled(capability, scope)) return Allow(AuthorizationReason.NotEnrolled, capability, scope);
            if (!options.Value.Authentication.Enabled) return Allow(AuthorizationReason.AuthenticationDisabled, capability, scope);
            if (principal?.Identity?.IsAuthenticated is not true) return Deny(AuthorizationReason.NoPrincipal, capability, scope);
            if (IsConfiguredApplicationCapability(principal, capability))
            {
                return Allow(AuthorizationReason.Granted, capability, scope);
            }

            return IsOrdinaryStoreScope(capability, scope)
                ? DecideStore(principal, capability, scope, services)
                : DecideAdministrator(principal, capability, scope, services);
        }
        catch (Exception exception)
        {
            LogFailure(exception, capability);
            return Deny(AuthorizationReason.Failed, capability, scope);
        }
    }

    static bool IsKnown(Capability capability) => capability is not null
        && (WellKnownCapabilities.Administrator.Contains(capability) || WellKnownCapabilities.StoreScoped.Contains(capability));

    static bool IsOrdinaryStoreScope(Capability capability, AuthorizationScope scope) => WellKnownCapabilities.StoreScoped.Contains(capability)
        && scope.EventStore is not null && !SystemStoreAccess.IsSystem(scope.EventStore);

    static bool IsOrdinaryCapability(Capability capability) => capability == WellKnownCapabilities.ReadEventStore
        || capability == WellKnownCapabilities.AppendEventStore || capability == WellKnownCapabilities.ManageEventStore;

    static bool IsUnenrolled(Capability capability, AuthorizationScope scope) =>
        capability == WellKnownCapabilities.OperateEventStore
        && scope.EventStore is not null
        && !SystemStoreAccess.IsSystem(scope.EventStore);

    static bool IsTrustedProxyUser(ClaimsPrincipal principal, Authentication authentication) =>
        authentication.Http.IsTrustedProxy && TrustedProxyUsers.Is(principal);

    static bool IsConfiguredClientClaim(Claim claim, HashSet<string> claimTypes, IEnumerable<string> configured) =>
        claimTypes.Contains(claim.Type) && !string.IsNullOrEmpty(claim.Value) &&
        configured.Any(_ => string.Equals(_, claim.Value, StringComparison.Ordinal));

    static bool IsExternalAdministrator(PrincipalKey holder, ClaimsPrincipal principal, Authentication authentication) =>
        holder.Issuer != PrincipalKey.LocalIssuer && ExternalAdministratorClaims.Grants(principal, authentication.ExternalAdministratorClaim);

    static Task<AuthorizationDecision> AllowAsExternalAdministrator(Capability capability, AuthorizationScope scope) =>
        Task.FromResult(AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, scope) with { ByExternalAdministrator = true });

    static bool CanAccessUnenrolledStore(ClaimsPrincipal principal, Authentication authentication) =>
        PrincipalKey.IsLocalUser(principal, authentication) || IsTrustedProxyUser(principal, authentication);

    /// <summary>
    /// Gets whether the principal is an application the operator configured for exactly this capability: enrolling this kernel
    /// (<c language="text">Federation:Enrollment:Applications</c>) or managing the hosted federation it is the authority for
    /// (<c language="text">Federation:Hosted:Applications</c>). Each list grants its one capability and nothing else.
    /// </summary>
    /// <param name="principal">The authenticated caller.</param>
    /// <param name="capability">The requested capability.</param>
    /// <returns>True when the caller is configured for the capability.</returns>
    bool IsConfiguredApplicationCapability(ClaimsPrincipal principal, Capability capability)
    {
        var federation = options.Value.Federation;
        if (capability == WellKnownCapabilities.EnrollFederation) return IsConfiguredApplication(principal, federation.Enrollment.Applications);
        if (capability == WellKnownCapabilities.ManageFederation) return IsConfiguredApplication(principal, federation.Hosted.Applications);
        return false;
    }

    /// <summary>
    /// Gets whether the principal is an application whose client id is in the configured list.
    /// </summary>
    /// <remarks>
    /// Decided from the already-validated claims and the configuration alone: no I/O and no cached result. A principal that carries
    /// a user marker, or that a trusted proxy authenticated, is never an application. With the internal authority the client id is the name claim Chronicle itself minted
    /// into the token, and an identity validated by an external authority never counts for it. With an external authority the
    /// client id is the client id or authorized-party claim, and it counts only
    /// on an identity validated by that authority that also carries <c language="text">Authentication:ExternalApplicationClaim</c>.
    /// Without that setting the lists grant nothing with an external authority.
    /// </remarks>
    /// <param name="principal">The authenticated caller.</param>
    /// <param name="configured">The client ids of the configured applications.</param>
    /// <returns>True when the caller is a configured application.</returns>
    bool IsConfiguredApplication(ClaimsPrincipal principal, IEnumerable<string>? configured)
    {
        if (configured?.Any() is not true)
        {
            return false;
        }

        if (principal.HasClaim(ChronicleClaimTypes.Principal, ChronicleClaimTypes.User)
            || principal.Claims.Any(_ => _.Type == ChronicleClaims.PrincipalKind)
            || TrustedProxyUsers.Is(principal))
        {
            return false;
        }

        var authentication = options.Value.Authentication;
        return authentication.UseInternalAuthority
            ? principal.Identities.Where(_ => !ExternalAuthority.Validated(_)).SelectMany(_ => _.Claims).Any(claim => IsConfiguredClientClaim(claim, _internalClientClaims, configured))
            : ExternalApplicationClaims.IsApplication(principal, authentication.ExternalApplicationClaim, configured);
    }

    void LogFailure(Exception exception, Capability? capability) => logger.AuthorizationDecisionFailed(exception, capability?.Value ?? string.Empty);

    Task<AuthorizationDecision> Allow(AuthorizationReason reason, Capability capability, AuthorizationScope scope) => Inputs.Result(reason, capability, scope, true);
    Task<AuthorizationDecision> Deny(AuthorizationReason reason, Capability capability, AuthorizationScope scope) => Inputs.Result(reason, capability, scope, false);

    Task<AuthorizationDecision> DecideStore(ClaimsPrincipal principal, Capability capability, AuthorizationScope scope, IServiceProvider? services)
    {
        var authentication = options.Value.Authentication;
        var holder = PrincipalKey.From(principal, authentication);
        if (holder.IsUnidentified)
        {
            return IsOrdinaryCapability(capability)
                ? Deny(AuthorizationReason.NoPrincipal, capability, scope)
                : DecideAdministrator(principal, capability, scope, services);
        }
        if (authentication.EnforceStoreEntitlements && cache?.IsFresh is not true) return Deny(AuthorizationReason.Failed, capability, scope);
        if (HasCachedGrant(holder, capability, scope)) return Allow(AuthorizationReason.Granted, capability, scope);
        if (IsExternalAdministrator(holder, principal, authentication)) return AllowAsExternalAdministrator(capability, scope);
        if (!IsOrdinaryCapability(capability)) return DecideAdministrator(principal, capability, scope, services);
        return CanAccessUnenrolledStore(principal, authentication)
            ? Allow(AuthorizationReason.NotEnrolled, capability, scope)
            : Deny(AuthorizationReason.NotGranted, capability, scope);
    }

    bool HasCachedGrant(PrincipalKey holder, Capability capability, AuthorizationScope scope)
    {
        var snapshot = cache?.Snapshot;
        if (snapshot is null || !cache!.IsFresh) return false;
        if (!snapshot.Allows(holder, scope.EventStore!, scope.Namespace, WellKnownCapabilities.AccessOf(capability))) return false;
        return ReferenceEquals(snapshot, cache.Snapshot) && cache.IsFresh;
    }

    async Task<AuthorizationDecision> DecideAdministrator(ClaimsPrincipal principal, Capability capability, AuthorizationScope scope, IServiceProvider? services)
    {
        try
        {
            if (services is null) return AuthorizationDecision.Deny(AuthorizationReason.Failed, capability, scope);
            var administrators = services.GetRequiredService<IAdministratorAuthorization>();
            return await administrators.IsAuthorized(principal)
                ? AuthorizationDecision.Allow(AuthorizationReason.Granted, capability, scope)
                : AuthorizationDecision.Deny(AuthorizationReason.NotGranted, capability, scope);
        }
        catch (Exception exception)
        {
            logger.AuthorizationDecisionFailed(exception, capability.Value);
            return AuthorizationDecision.Deny(AuthorizationReason.Failed, capability, scope);
        }
    }
}
