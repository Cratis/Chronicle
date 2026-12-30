// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the command for removing a secret of an event store, or one of its namespaces.
/// </summary>
/// <param name="EventStore">The event store the secret belongs to.</param>
/// <param name="Namespace">The namespace the secret belongs to; empty for an event store secret.</param>
/// <param name="Name">The name of the secret.</param>
[Command]
[BelongsTo(WellKnownServices.Secrets)]
public record RemoveSecret(EventStoreName EventStore, EventStoreNamespaceName Namespace, string Name)
{
    /// <summary>
    /// Handles the command by removing the secret.
    /// </summary>
    /// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
    /// <param name="logger">The <see cref="ILogger"/>.</param>
    /// <returns>True if the secret existed; false otherwise.</returns>
    public async Task<bool> Handle(ISecretStore store, ILogger<RemoveSecret> logger)
    {
        var address = new SecretAddress(EventStore.Value, Namespace?.Value ?? string.Empty, Name);
        var removed = await store.Remove(address);
        if (removed)
        {
            logger.SecretRemoved(Name, address.Scope);
        }

        return removed;
    }
}
