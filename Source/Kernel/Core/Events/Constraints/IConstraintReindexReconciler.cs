// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Defines the system that starts the constraint index rebuilds an event store still owes.
/// </summary>
/// <remarks>
/// The key is the name of the event store. <see cref="IConstraints.Register"/> must never wait for this grain: a pass calls
/// back into <see cref="IConstraints"/>, and the two would wait for each other.
/// </remarks>
public interface IConstraintReindexReconciler : IGrainWithStringKey
{
    /// <summary>
    /// Try to start every rebuild that is owed, and remove the obligations that nothing is owed for anymore.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [ResponseTimeout("00:04:00")]
    Task Reconcile();

    /// <summary>
    /// Record rebuilds that were started by someone else, so that they are not started once more.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the event sequence is in.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> being rebuilt.</param>
    /// <param name="changes">The constraints a stored job rebuilds, with the revision it was requested for.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A constraint whose stored definition has another revision stays owed. One-way, so that an operator is not kept waiting
    /// for a pass that is in progress.
    /// </remarks>
    [OneWay]
    Task Cover(EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IReadOnlyCollection<ConstraintDefinitionChange> changes);
}
