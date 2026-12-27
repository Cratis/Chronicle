// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

public class a_two_partition_reactor_replay : a_running_reactor_replay
{
    protected EventSequenceNumber _tail = 5UL;

    protected override int NumberOfPartitions => 2;

    protected IEnumerable<EventSequenceNumber> ReportedPositions => _observer.ReceivedCalls()
        .Where(call =>
            string.Equals(call.GetMethodInfo().Name, nameof(IObserver.Replayed), StringComparison.Ordinal) ||
            string.Equals(call.GetMethodInfo().Name, nameof(IObserver.ReplayedSuccessfullySince), StringComparison.Ordinal))
        .Select(call => call.GetArguments().OfType<EventSequenceNumber>().First());

    protected override void ConfigureSilo()
    {
        base.ConfigureSilo();
        var sequence = Substitute.For<IEventSequenceStorage>();
        _namespaceStorage.GetEventSequence(_request.ObserverKey.EventSequenceId).Returns(sequence);
        sequence.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamId>(),
            Arg.Any<EventStreamType>()).Returns(_ => Task.FromResult(_tail));
    }

    protected async Task CompleteReplay(EventSequenceNumber secondPartitionPosition)
    {
        await Succeed(0, HandledThrough(5UL));
        if (secondPartitionPosition > _tail)
        {
            // The first partition gets event 6 after its step exits, then the second partition gets event 7.
            _tail = secondPartitionPosition;
        }

        await Succeed(1, HandledThrough(secondPartitionPosition));
        await _job.CompletionNotification;
    }

    static HandleEventsForPartitionResult HandledThrough(EventSequenceNumber position) => new(position)
    {
        LastScannedEventSequenceNumber = position,
        AllReadEventsAcknowledged = true
    };
}
