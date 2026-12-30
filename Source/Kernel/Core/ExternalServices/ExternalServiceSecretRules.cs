// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Holds the rule that a secret an operation declares must exist, so a missing secret fails when the service is registered rather than on the first write.
/// </summary>
public static class ExternalServiceSecretRules
{
    /// <summary>
    /// Finds the declared secrets an event store cannot see.
    /// </summary>
    /// <param name="resolver">The <see cref="ISecretResolver"/>; without one nothing is checked.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the service is registered in.</param>
    /// <param name="service">The name of the service, for the message.</param>
    /// <param name="writes">The <see cref="ExternalServiceWrites"/>, if any.</param>
    /// <returns>A problem for each declared secret that is not stored in any scope the event store sees, naming the secret and what uses it.</returns>
    /// <remarks>
    /// A name that holds a placeholder such as <c language="csharp">{key}</c> names a different secret for each instance, so it is checked when a request is built.
    /// </remarks>
    public static async Task<IReadOnlyList<string>> Missing(ISecretResolver? resolver, EventStoreName eventStore, string service, ExternalServiceWrites? writes)
    {
        var problems = new List<string>();
        if (resolver is null) return problems;

        foreach (var (operation, use, secret) in ExternalServiceWritesRules.DeclaredSecrets(writes).Distinct())
        {
            if (ExternalServiceWritesRules.HasPlaceholder(secret) || !SecretAddress.IsValidName(secret)) continue;
            if (!await resolver.Exists(eventStore, secret))
            {
                problems.Add($"The secret '{secret}' that the {use} of operation '{operation}' of external service '{service}' takes is not stored for event store '{eventStore}'. Set it first.");
            }
        }

        return problems;
    }
}
