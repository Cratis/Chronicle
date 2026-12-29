// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

public class after_one_whose_content_was_removed : given.a_parking_futures_grain
{
    ProjectionFuture _withoutContent;
    ProjectionFuture _withContent;
    ProjectionFutures _grain;
    ReadmitResult _result;

    async Task Establish()
    {
        _withoutContent = WithIdInOrder(Future(1), 0);
        _withContent = WithIdInOrder(Future(2), 1);
        await Park(_withoutContent, _withContent);
        await _persisted.StripAndPark(_projectionId, _withoutContent.Id, ParkReason.EventNotFound, FuturesTelemetry.Now);
        Append(_withContent);
        _grain = await Activate(batchSize: 1);
    }

    async Task Because() => _result = await _grain.Readmit([_withoutContent.Id, _withContent.Id], _currentSequence);

    [Fact] void should_readmit_only_the_one_with_content() => _result.ShouldEqual(new ReadmitResult(1, 1, 1));
    [Fact] async Task should_make_the_one_with_content_pending() => (await Pending()).Select(future => future.Id).ShouldContainOnly(_withContent.Id);
    [Fact] async Task should_keep_the_one_without_content_parked() => (await Parked()).Single().Future.Id.ShouldEqual(_withoutContent.Id);
    [Fact] void should_read_only_the_event_of_the_one_with_content() => SequenceNumbersRead.ShouldEqual([2UL]);
}
