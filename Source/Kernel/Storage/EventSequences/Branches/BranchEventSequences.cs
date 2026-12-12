// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Creates the <see cref="IEventSequenceStorage"/> of an event sequence, reading the event log of a rehearsal or branch as one sequence.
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
    /// <returns>For the event log of a rehearsal or branch, a <see cref="BranchEventSequenceStorage"/>; otherwise <paramref name="own"/>.</returns>
    /// <remarks>
    /// <para>
    /// A branch is a snapshot of its origin's event log: it reads the origin up to the fork point, then its own events.
    /// </para>
    /// <para>
    /// A rehearsal sees production live. Its event log is numbered on from production's tail at its first own event, which
    /// is that event's watermark, and holds its own events and copies of production's later events after it. It reads production's events up to that point from production's event log, marked as
    /// copies (see <see cref="MirroredEventSequenceStorage"/>), so the whole history a rehearsal sees is one sequence a
    /// replay can rebuild its read models from. Before its first own event it reads nothing.
    /// </para>
    /// <para>
    /// Every other event sequence of a rehearsal or branch starts empty, so its events are its own.
    /// </para>
    /// </remarks>
    public static IEventSequenceStorage For(
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        IEventSequenceStorage own,
        Func<IEventStoreStorage> eventStore)
    {
        if (!eventSequenceId.IsEventLog || !BranchScope.TryParse(@namespace, out var scope))
        {
            return own;
        }

        var origin = eventStore().GetNamespace(scope.OriginNamespace).GetEventSequence(eventSequenceId);
        Func<Task<EventSequenceNumber?>> forkPoint;
        if (scope.IsRehearsal)
        {
            origin = new MirroredEventSequenceStorage(origin);
            forkPoint = () => ProductionTailAtFirstOwnEvent(own);
        }
        else
        {
            forkPoint = async () => (await eventStore().GetNamespace(scope.Namespace).Branches.GetOpen()).FirstOrDefault(scope.Describes)?.ForkPoint;
        }

        // A merged rehearsal is deleted and starts over on its next use, at production's tail then.
        return own is INamespaceFencedEventSequenceStorage
            ? new FencedBranchEventSequenceStorage(own, origin, forkPoint, rememberForkPoint: scope.IsBranch)
            : new BranchEventSequenceStorage(own, origin, forkPoint, rememberForkPoint: scope.IsBranch);
    }

    /// <summary>
    /// Get the tail of production a rehearsal's event log reads production's event log up to: the watermark of its first
    /// own event, which is numbered right after it.
    /// </summary>
    /// <param name="own">The <see cref="IEventSequenceStorage"/> holding the rehearsal's own events.</param>
    /// <returns>The tail, or null before the rehearsal's first own event or when production had no events then.</returns>
    static async Task<EventSequenceNumber?> ProductionTailAtFirstOwnEvent(IEventSequenceStorage own)
    {
        var head = await own.GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber.First);
        return head.IsActualValue && head.Value > EventSequenceNumber.First.Value ? head - 1 : null;
    }
}
