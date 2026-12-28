// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Tells this kernel which local event store its dial link to the authority it enrolled with feeds, so a kernel enrolled by redeeming a code
/// connects without being configured for it beforehand. No restart is needed.
/// </summary>
/// <remarks>
/// Idempotent: telling it the same thing again changes nothing, and configuration that enables dialing (<c language="text">Federation:Dial</c>) wins.
/// </remarks>
/// <param name="EventStore">The local event store whose inbox receives the authority's events and whose outbox is served.</param>
/// <param name="Namespace">The local namespace.</param>
/// <param name="LogicalSource">The logical source name local consumer code refers to the authority by.</param>
/// <param name="Serve">Whether to also serve the public outbox of the event store to the authority over the same connection.</param>
/// <param name="ServeEventTypes">The event types served. Empty serves every public event type.</param>
[Command]
[Cratis.Arc.Authorization.Authorize(Policy = WellKnownAuthorizationPolicies.FederationEnrollment)]
[BelongsTo(WellKnownServices.Federation)]
public record ConfigureFederationDial(string EventStore, string Namespace, string LogicalSource, bool Serve, IEnumerable<string> ServeEventTypes)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="registry">The <see cref="IFederationRegistry"/> to configure the dial link with.</param>
    /// <param name="identities">The <see cref="IFederationEnrolledIdentities"/> telling whether this kernel is enrolled.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving the caller.</param>
    /// <param name="administratorAuthorization">The <see cref="IAdministratorAuthorization"/> telling whether the caller may move the binding.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidFederationBinding">Thrown when a caller that is not an administrator calls before the kernel is enrolled.</exception>
    public async Task Handle(
        IFederationRegistry registry,
        IFederationEnrolledIdentities identities,
        ICurrentPrincipalAccessor principalAccessor,
        IAdministratorAuthorization administratorAuthorization)
    {
        var principal = principalAccessor.Current;

        // AdministratorOperations can succeed in audit mode without granting administrator privileges.
        var isAdministrator = principal is not null && await administratorAuthorization.IsAuthorized(principal);
        if (!isAdministrator && await identities.Get() is null)
        {
            throw new InvalidFederationBinding(FederationDial.BindingId, "this kernel is not enrolled yet; redeem an enrollment code first");
        }

        await registry.ConfigureDial(
            new()
            {
                Enabled = true,
                EventStore = EventStore,
                Namespace = Namespace,
                LogicalSource = LogicalSource,
                Serve = Serve,
                ServeEventTypes = [.. ServeEventTypes]
            },
            !isAdministrator);
    }
}
