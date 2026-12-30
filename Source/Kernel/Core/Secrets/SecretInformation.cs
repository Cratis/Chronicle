// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents the read model for a stored secret. It describes the secret and never carries its value.
/// </summary>
/// <param name="Id">Identifies the secret among those of every scope: the scope, event store, namespace and name. It carries no value.</param>
/// <param name="Name">The name of the secret.</param>
/// <param name="Scope">The <see cref="SecretScope"/> the secret is stored in.</param>
/// <param name="EventStore">The event store of the secret; empty for a global secret.</param>
/// <param name="Namespace">The namespace of the secret; empty for a global or an event store secret.</param>
/// <param name="Modified">When the secret was last set.</param>
[ReadModel]
[BelongsTo(WellKnownServices.Secrets)]
public record SecretInformation(string Id, string Name, SecretScope Scope, string EventStore, string Namespace, DateTimeOffset Modified)
{
    /// <summary>
    /// Gets the secrets an event store can see: the global ones, its own and those of each of its namespaces. Names and scopes only.
    /// </summary>
    /// <param name="eventStore">The event store to list secrets for.</param>
    /// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
    /// <returns>A collection of <see cref="SecretInformation"/>.</returns>
    public static async Task<IEnumerable<SecretInformation>> AllSecrets(EventStoreName eventStore, ISecretStore store) =>
        SecretInformationConverters.ToReadModel(await store.List(eventStore.Value));
}
