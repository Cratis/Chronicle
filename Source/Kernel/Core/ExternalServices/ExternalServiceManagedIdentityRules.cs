// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Describes what must hold for an external service to authorize with a managed or workload identity: the same
/// operator approval of identity, scope and host a webhook target is held to. A token is acquired when the service is called,
/// so a service can be registered before its identity exists.
/// </summary>
/// <param name="TargetPolicy">The <see cref="IExternalServiceTargetPolicy"/> holding the operator approvals. Without it nothing is approved.</param>
public record ExternalServiceManagedIdentityRules(IExternalServiceTargetPolicy? TargetPolicy)
{
    /// <summary>
    /// Finds what is wrong with a managed identity requested for an external service.
    /// </summary>
    /// <param name="clientId">The client identifier, or empty for the system-assigned identity.</param>
    /// <param name="scope">The scope requested for the service.</param>
    /// <param name="url">The base URL of the service.</param>
    /// <param name="eventStore">The event store the service belongs to.</param>
    /// <returns>The problems, empty when the identity can be used.</returns>
    public IEnumerable<string> Problems(string clientId, string scope, string url, EventStoreName eventStore)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            return ["Managed identity scope is required when using managed identity authorization."];
        }

        var approval = TargetPolicy?.CheckManagedIdentity(new Concepts.Security.ManagedIdentityAuthorization(clientId ?? string.Empty, scope), url, eventStore);
        return approval switch
        {
            null => ["Managed identity is not available for external services."],
            { IsAllowed: false } => [approval.Reason],
            _ => []
        };
    }
}
