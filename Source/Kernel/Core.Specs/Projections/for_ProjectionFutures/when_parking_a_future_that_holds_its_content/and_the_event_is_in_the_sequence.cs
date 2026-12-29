// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_parking_a_future_that_holds_its_content;

public class and_the_event_is_in_the_sequence : given.a_pending_future_with_content
{
    ParkedProjectionFuture _parked;

    void Establish() => Append(_future);

    async Task Because()
    {
        await ParkFuture();
        _parked = (await Parked()).Single();
    }

    [Fact] void should_report_it_as_parked() => _isParked.ShouldBeTrue();
    [Fact] void should_keep_the_reported_reason() => _parked.Reason.ShouldEqual(ParkReason.ChildPathNotFound);
    [Fact] void should_store_a_reference_to_the_event() => (_parked.Future.IsReference, _parked.Future.EventSequenceId).ShouldEqual((true, _currentSequence));
    [Fact] void should_not_store_the_content() => _parked.Future.Event.Content.ShouldBeEmpty();
    [Fact] void should_not_store_the_parent_key() => _parked.Future.CanonicalParentKey.ShouldBeNull();
}
