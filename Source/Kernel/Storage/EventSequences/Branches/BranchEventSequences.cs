// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Creates the <see cref="IEventSequenceStorage"/> of an event sequence, reading the event log of a branch as one sequence.
/// </summary>
public static class BranchEventSequences
{
    /// <summary>
    /// Get the <see cref="IEventSequenceStorage"/> an event sequence of a namespace is read and written through.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/>.</param>
    /// <param name="own">The <see cref="IEventSequenceStorage"/> holding the namespace's own events.</param>
    /// <param name="eventStore">Provides the <see cref="IEventStoreStorage"/> of the event store.</param>
    /// <returns>For the event log of a branch, a <see cref="BranchEventSequenceStorage"/>; otherwise <paramref name="own"/>.</returns>
    /// <remarks>
    /// A branch is a snapshot of its origin's event log. Every other event sequence of a branch starts empty, and a
    /// rehearsal sees main live, so their events are their own.
    /// </remarks>
    public static IEventSequenceStorage For(
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        IEventSequenceStorage own,
        Func<IEventStoreStorage> eventStore)
    {
        if (!eventSequenceId.IsEventLog || !BranchScope.TryParse(@namespace, out var scope) || !scope.IsBranch)
        {
            return own;
        }

        var origin = eventStore().GetNamespace(scope.OriginNamespace).GetEventSequence(eventSequenceId);
        async Task<EventSequenceNumber?> ForkPoint() =>
            (await eventStore().GetNamespace(scope.Namespace).Branches.GetOpen()).FirstOrDefault(scope.Describes)?.ForkPoint;

        return own is INamespaceFencedEventSequenceStorage
            ? new FencedBranchEventSequenceStorage(own, origin, ForkPoint)
            : new BranchEventSequenceStorage(own, origin, ForkPoint);
    }
}
