// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_parking_a_future_that_holds_its_content;

public class and_the_redaction_does_not_tell_the_event_type : given.a_pending_future_with_content
{
    void Establish() => RedactWithoutOriginalEventType(_future);

    async Task Because() => await ParkFuture();

    [Fact] void should_report_it_as_no_longer_pending() => _isParked.ShouldBeTrue();
    [Fact] async Task should_keep_it_parked_because_its_event_is_not_found() => (await Parked()).Single().Reason.ShouldEqual(ParkReason.EventNotFound);
    [Fact] async Task should_remove_its_content() => (await Parked()).Single().Future.Event.Content.ShouldBeEmpty();
    [Fact] async Task should_remove_its_parent_key() => (await Parked()).Single().Future.CanonicalParentKey.ShouldBeNull();
    [Fact] async Task should_not_hold_it_as_pending() => (await _grain.GetFutures()).ShouldBeEmpty();
}
