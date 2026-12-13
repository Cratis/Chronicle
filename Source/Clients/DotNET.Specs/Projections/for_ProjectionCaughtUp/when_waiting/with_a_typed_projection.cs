// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Projections.for_ProjectionCaughtUp.when_waiting;

public class with_a_typed_projection : given.two_projections
{
    WaitForObserversCaughtUpRequest _request;
    ProjectionCaughtUpResult _result;

    void Establish() => _observers.WaitForCaughtUp(Arg.Any<WaitForObserversCaughtUpRequest>(), Arg.Any<CallContext>())
        .Returns(call =>
        {
            _request = call.ArgAt<WaitForObserversCaughtUpRequest>(0);
            return new WaitForObserverCompletionResponse { IsSuccess = true };
        });

    async Task Because() => _result = await _projections.WaitTillCaughtUp<InboxProjection>(TimeSpan.Zero);

    [Fact]
    void should_check_only_that_projection_on_its_event_sequence()
    {
        _request.EventStore.ShouldEqual("test-store");
        _request.Namespace.ShouldEqual("test-namespace");
        _request.EventSequenceId.ShouldEqual("chosen-sequence");
        _request.ObserverIds.ShouldContainOnly("inbox-projection");
        _request.TimeoutMilliseconds.ShouldEqual(1L);
    }

    [Fact] void should_report_that_the_projection_is_caught_up() => _result.IsCaughtUp.ShouldBeTrue();
}
