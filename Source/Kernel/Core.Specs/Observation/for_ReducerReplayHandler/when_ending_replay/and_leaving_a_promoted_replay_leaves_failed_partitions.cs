// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_ending_replay;

public class and_leaving_a_promoted_replay_leaves_failed_partitions : given.a_reducer_replay_handler
{
    Result<ICanHandleReplayForObserver.Error> _result;

    void Establish()
    {
        _replayContexts.TryGet(_readModelIdentifier).Returns(GetContextError.NotFound);
        _sink.LeavePromotedReplay().Returns(Task.FromResult<IEnumerable<FailedPartition>>([new FailedPartition("partition", 42UL)]));
    }

    async Task Because() => _result = await _handler.EndReplayFor(_observerDetails);

    [Fact] void should_report_that_there_was_no_context() => ErrorOf(_result).ShouldEqual(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext);
    [Fact] void should_record_the_failed_partition() => _observer.Received(1).PartitionFailed((Key)"partition", (EventSequenceNumber)42UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<Concepts.Observation.FailureKind>());
}
