// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

public class and_saving_it_on_its_own_fails : given.a_waiting_change_to_a_child
{
    ISink _failingSink;
    Exception _error;

    void Establish()
    {
        _changes.AddChild<ExpandoObject>("[children]", "id", Second, [SetName("[children].name", "before")], IndexersFor(Second));
        _failingSink = Substitute.For<ISink>();
        _failingSink.ApplyChangesWithResult(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult(SinkWriteResult.Applied([])));
        _failingSink.ApplyChangesImmediately(default!, default!, default!, default).ReturnsForAnyArgs(Task.FromException<IEnumerable<FailedPartition>>(new InvalidOperationException()));
        _step = new SaveChanges(_failingSink, Substitute.For<IChangesetStorage>(), false, _logger, _futures);
    }

    async Task Because() => _error = await Catch.Exception(() => Save("[children].name", IndexersFor(First)));

    [Fact] void should_have_saved_the_event_itself() => _failingSink.ReceivedWithAnyArgs(1).ApplyChangesWithResult(default!, default!, default!, default);
    [Fact] void should_keep_the_waiting_change() => _futures.DidNotReceiveWithAnyArgs().ResolveFuture(default!);
    [Fact] void should_fail_the_event() => _error.ShouldBeOfExactType<InvalidOperationException>();
}
