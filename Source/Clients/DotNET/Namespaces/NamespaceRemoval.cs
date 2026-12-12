// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Namespaces;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Removes a namespace pinned to the incarnation the caller means to remove.</summary>
/// <param name="eventStore">The event store.</param>
/// <param name="servicesAccessor">The kernel services.</param>
internal class NamespaceRemoval(EventStoreName eventStore, IChronicleServicesAccessor servicesAccessor)
{
    /// <summary>Removes the namespace only when the incarnation is the current one.</summary>
    /// <param name="namespace">The namespace to remove.</param>
    /// <param name="incarnation">The incarnation to remove.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ArgumentException">The incarnation is empty.</exception>
    /// <exception cref="NamespaceBindingsNotSupported">The kernel does not implement removal of a pinned incarnation.</exception>
    internal async Task Remove(EventStoreNamespaceName @namespace, NamespaceIncarnationId incarnation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(@namespace);
        ArgumentNullException.ThrowIfNull(incarnation);
        if (incarnation.Value == Guid.Empty) throw new ArgumentException("The incarnation must not be empty.", nameof(incarnation));

        // The route itself is the guard: a kernel that cannot check the incarnation answers Unimplemented for it, so a
        // reconnect to an older kernel can never turn this into an unpinned removal.
        try
        {
            var services = await servicesAccessor.GetServices(cancellationToken);
            await services.Namespaces.RemoveNamespaceIncarnation(
                new RemoveNamespaceIncarnationRequest { EventStore = eventStore, Namespace = @namespace.Value, Incarnation = incarnation.Value },
                new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess();
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new NamespaceBindingsNotSupported();
        }
    }
}
