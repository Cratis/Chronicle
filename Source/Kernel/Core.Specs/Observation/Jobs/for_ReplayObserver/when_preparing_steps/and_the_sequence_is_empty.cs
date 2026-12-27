// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

/// <summary>
/// The sequence is empty when the end is read, while the key index already lists a partition that was added since.
/// </summary>
public class and_the_sequence_is_empty : given.a_running_reactor_replay
{
    protected override bool StartIsExpectedToSucceed => false;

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
            Arg.Any<EventStreamType>()).Returns(Task.FromResult(EventSequenceNumber.Unavailable));
    }

    Task Because() => _job.CompletionNotification;

    [Fact] void should_not_list_the_partitions() => _keyIndex.DidNotReceive().GetKeys(Arg.Any<EventSequenceNumber>());

    [Fact]
    void should_report_that_nothing_was_handled() => _observer.ReceivedCalls()
        .Where(call =>
            string.Equals(call.GetMethodInfo().Name, nameof(IObserver.Replayed), StringComparison.Ordinal) ||
            string.Equals(call.GetMethodInfo().Name, nameof(IObserver.ReplayedSuccessfullySince), StringComparison.Ordinal))
        .Select(call => call.GetArguments().OfType<EventSequenceNumber>().First())
        .ShouldEqual([EventSequenceNumber.Unavailable]);
}
