// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

public class and_the_redacted_event_is_of_another_type : given.a_parking_futures_grain
{
    ProjectionFuture _future;
    ProjectionFutures _grain;
    ReadmitResult _result;

    async Task Establish()
    {
        _future = Future(1);
        await Park(_future);
        Redact(_future, originalEventType: "another");
        _grain = await Activate();
    }

    async Task Because() => _result = await _grain.Readmit([_future.Id], _currentSequence);

    [Fact] void should_not_readmit_it() => _result.ShouldEqual(new ReadmitResult(0, 1, 1));
    [Fact] async Task should_keep_it_parked_with_its_content() => (await Parked()).Single().Future.ShouldEqual(_future);
    [Fact] async Task should_not_make_it_pending() => (await Pending()).Length.ShouldEqual(0);
}
