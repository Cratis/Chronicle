// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_ObserverService.when_reopening_replay;

public class with_handler_results : Specification
{
    Exception _failure;

    void Because() => _failure = Cratis.Specifications.Catch.Exception(() => ObserverService.EnsureReplayResumed(
    [
        Result.Failed(ICanHandleReplayForObserver.Error.CannotHandle),
        Result.Failed(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext)
    ]));

    [Fact] void should_surface_the_context_failure() => _failure.ShouldBeOfExactType<InvalidOperationException>();

    [Fact]
    void should_allow_handlers_that_do_not_apply() => Cratis.Specifications.Catch.Exception(() => ObserverService.EnsureReplayResumed(
        [Result.Failed(ICanHandleReplayForObserver.Error.CannotHandle)])).ShouldBeNull();
}
