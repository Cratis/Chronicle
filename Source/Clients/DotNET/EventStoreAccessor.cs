// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>
/// Provides access to the configured event store in the namespace selected for the scope.
/// </summary>
/// <param name="client">The Chronicle client.</param>
/// <param name="eventStore">The configured event store name.</param>
/// <param name="namespace">The namespace selected for the scope.</param>
internal sealed class EventStoreAccessor(IChronicleClient client, EventStoreName eventStore, EventStoreNamespaceName @namespace) : IEventStoreAccessor
{
    /// <inheritdoc/>
    public EventStoreNamespaceName Namespace { get; } = @namespace;

    /// <inheritdoc/>
    public Task<IEventStore> GetEventStore(CancellationToken cancellationToken = default)
    {
        var open = client.GetEventStore(eventStore, Namespace);
        return open.IsCompleted || !cancellationToken.CanBeCanceled ? open : open.WaitAsync(cancellationToken);
    }
}
