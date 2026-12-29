// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

public class and_the_redaction_tells_a_blank_event_type : given.a_parking_futures_grain
{
    ProjectionFuture _future;
    ProjectionFutures _grain;
    ReadmitResult _result;

    async Task Establish()
    {
        _future = Future(1);
        await Park(_future);
        Redact(_future, originalEventType: " ");
        _grain = await Activate();
    }

    async Task Because() => _result = await _grain.Readmit([_future.Id], _currentSequence);

    [Fact] void should_not_readmit_it() => _result.ShouldEqual(new ReadmitResult(0, 1, 1));
    [Fact] async Task should_keep_it_parked_because_its_event_is_not_found() => (await Parked()).Single().Reason.ShouldEqual(ParkReason.EventNotFound);
    [Fact] async Task should_remove_its_content() => (await Parked()).Single().Future.Event.Content.ShouldBeEmpty();
    [Fact] async Task should_remove_its_parent_key() => (await Parked()).Single().Future.CanonicalParentKey.ShouldBeNull();
}
