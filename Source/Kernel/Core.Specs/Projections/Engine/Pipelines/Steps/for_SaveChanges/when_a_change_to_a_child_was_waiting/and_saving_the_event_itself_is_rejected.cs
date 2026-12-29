// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_saving_the_event_itself_is_rejected : given.a_waiting_change_saved_on_its_own
{
    protected override IEnumerable<FailedPartition> FailuresOfTheEvent => [new(_context.Event.Context.EventSourceId, _context.EventSequenceNumber)];

    protected override Task<IEnumerable<FailedPartition>> SaveOfTheWaitingChange => Task.FromResult(FailuresOfTheEvent);

    Task Because() => SaveWaitingChange();

    [Fact] void should_not_save_the_waiting_change() => _writingSink.DidNotReceiveWithAnyArgs().ApplyChangesImmediately(default!, default!, default!, default);
    [Fact] void should_keep_the_waiting_change() => _futures.DidNotReceiveWithAnyArgs().ResolveFuture(default!);
    [Fact] void should_fail_the_event() => _result.FailedPartitions.ShouldContainOnly(FailuresOfTheEvent);
}
