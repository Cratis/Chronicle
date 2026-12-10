// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Records a storage-verified outcome of an outstanding Drop or DeleteListing.</summary>
/// <param name="EventStore">The event store.</param>
/// <param name="Namespace">The namespace.</param>
/// <param name="OperationId">The observed removal operation, never automatically refreshed.</param>
/// <param name="ExpectedRevision">The observed revision, never automatically refreshed.</param>
[Command]
[BelongsTo(WellKnownServices.Namespaces)]
[StoreAccess(StoreAccess.Manage)]
public record ReconcileNamespaceRemoval(EventStoreName EventStore, EventStoreNamespaceName Namespace, Guid OperationId, long ExpectedRevision)
{
    /// <summary>Reconciles the exact observed removal checkpoint; use the status query to inspect progress.</summary>
    /// <param name="incarnations">The capability-gated namespace owners.</param>
    /// <returns>The reconciliation acknowledgement without continuing removal.</returns>
    public Task Handle(INamespaceIncarnations incarnations) => incarnations.Reconcile(EventStore, Namespace, OperationId, ExpectedRevision);
}
