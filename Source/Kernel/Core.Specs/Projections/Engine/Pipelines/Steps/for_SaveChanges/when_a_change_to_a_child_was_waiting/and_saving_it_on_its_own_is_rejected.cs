// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_saving_it_on_its_own_is_rejected : given.a_waiting_change_saved_on_its_own
{
    const string Reason = "the write was rejected";

    protected override Task<IEnumerable<FailedPartition>> SaveOfTheWaitingChange =>
        Task.FromResult<IEnumerable<FailedPartition>>([new(_waitingEvent.Context.EventSourceId, _context.EventSequenceNumber) { Reason = Reason }]);

    Task Because() => SaveWaitingChange();

    [Fact] void should_keep_the_waiting_change() => _futures.DidNotReceiveWithAnyArgs().ResolveFuture(default!);
    [Fact] void should_fail_the_event() => _result.FailedPartitions.ShouldContain(new FailedPartition(_context.Event.Context.EventSourceId, _context.EventSequenceNumber) { Reason = Reason });
    [Fact] void should_report_the_partition_the_change_came_from() => _result.FailedPartitions.ShouldContain(new FailedPartition(_waitingEvent.Context.EventSourceId, _context.EventSequenceNumber) { Reason = Reason });
}
