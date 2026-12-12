// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Namespaces;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Removes a namespace, optionally pinned to the incarnation the caller means to remove.</summary>
/// <param name="eventStore">The event store.</param>
/// <param name="connection">The kernel connection, consulted for the advertised capabilities.</param>
/// <param name="servicesAccessor">The kernel services.</param>
internal class NamespaceRemoval(EventStoreName eventStore, IChronicleConnection connection, IChronicleServicesAccessor servicesAccessor)
{
    /// <summary>Removes the namespace.</summary>
    /// <param name="namespace">The namespace to remove.</param>
    /// <param name="expectedIncarnation">The incarnation to remove, or null to remove whatever is current.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NamespaceBindingsNotSupported">An incarnation was given and the kernel cannot check it.</exception>
    internal async Task Remove(EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation, CancellationToken cancellationToken)
    {
        if (expectedIncarnation is not null) NamespaceRemovalSupport.Require(connection);
        var services = await servicesAccessor.GetServices(cancellationToken);
        await services.Namespaces.RemoveNamespace(
            new RemoveNamespaceRequest { EventStore = eventStore, Namespace = @namespace.Value, ExpectedIncarnation = expectedIncarnation?.Value },
            new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess();
    }
}
