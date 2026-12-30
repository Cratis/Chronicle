// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the command for storing a secret for an event store, or one of its namespaces, replacing a secret of the same name and scope.
/// </summary>
/// <param name="EventStore">The event store the secret belongs to.</param>
/// <param name="Namespace">The namespace the secret belongs to; empty for a secret every namespace of the event store sees.</param>
/// <param name="Name">The name operations refer to the secret by.</param>
/// <param name="Value">The value. The kernel never returns it: no query, event, log or error message carries it.</param>
/// <remarks>
/// A secret that has the same name in a namespace, an event store and globally is resolved from the narrowest scope.
/// Setting a secret needs the same access as managing the event store.
/// </remarks>
[Command]
[BelongsTo(WellKnownServices.Secrets)]
public record SetSecret(EventStoreName EventStore, EventStoreNamespaceName Namespace, string Name, string Value)
{
    /// <inheritdoc/>
    public override string ToString() => $"SetSecret {{ EventStore = {EventStore}, Namespace = {Namespace}, Name = {Name} }}";

    /// <summary>
    /// Handles the command by storing the secret.
    /// </summary>
    /// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
    /// <param name="logger">The <see cref="ILogger"/>.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Handle(ISecretStore store, ILogger<SetSecret> logger)
    {
        var address = new SecretAddress(EventStore.Value, Namespace?.Value ?? string.Empty, Name);
        await store.Set(address, Value);
        logger.SecretSet(Name, address.Scope);
    }
}
