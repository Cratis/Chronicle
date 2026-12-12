// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Removes a namespace only when its current incarnation is the one the caller means to remove.
/// </summary>
/// <remarks>
/// This is a separate operation, not an optional field on <see cref="RemoveNamespace"/>, so that a kernel that cannot
/// check the incarnation refuses the call as unimplemented instead of ignoring it and removing the replacement.
/// </remarks>
/// <param name="EventStore">The event store the namespace belongs to.</param>
/// <param name="Namespace">The namespace to remove.</param>
/// <param name="Incarnation">The incarnation to remove. A different current incarnation refuses the removal and changes nothing.</param>
[Command]
[BelongsTo(WellKnownServices.Namespaces)]
public record RemoveNamespaceIncarnation(EventStoreName EventStore, EventStoreNamespaceName Namespace, NamespaceIncarnationId Incarnation)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="remover">The <see cref="INamespaceRemover"/> that performs the removal.</param>
    /// <returns>Awaitable task.</returns>
    public Task Handle(INamespaceRemover remover) => remover.Remove(EventStore, Namespace, Incarnation);
}
