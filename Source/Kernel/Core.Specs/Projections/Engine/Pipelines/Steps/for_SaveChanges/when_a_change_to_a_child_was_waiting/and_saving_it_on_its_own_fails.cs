// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_saving_it_on_its_own_fails : given.a_waiting_change_saved_on_its_own
{
    Exception _error;

    protected override Task<IEnumerable<FailedPartition>> SaveOfTheWaitingChange => Task.FromException<IEnumerable<FailedPartition>>(new InvalidOperationException());

    async Task Because() => _error = await Catch.Exception(SaveWaitingChange);

    [Fact] void should_keep_the_waiting_change() => _futures.DidNotReceiveWithAnyArgs().ResolveFuture(default!);
    [Fact] void should_fail_the_event() => _error.ShouldBeOfExactType<InvalidOperationException>();
}
