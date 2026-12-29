// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_storage_throws_an_unrelated_cancellation : for_ReindexConstraintsStep.given.a_handoff_reindex_step
{
    void Establish() => _uniqueStorage.Save(Arg.Any<EventSourceId>(), _unique, EventSequenceNumber.First, Arg.Any<UniqueConstraintValue>(), Arg.Any<string>())
        .Returns(Task.FromException(new OperationCanceledException(new CancellationToken(true))));

    async Task Because() => await Perform();

    [Fact] void should_preserve_the_exception_as_a_failure() => _result.Match(_ => false, error => error is OperationCanceledException).ShouldBeTrue();
}
