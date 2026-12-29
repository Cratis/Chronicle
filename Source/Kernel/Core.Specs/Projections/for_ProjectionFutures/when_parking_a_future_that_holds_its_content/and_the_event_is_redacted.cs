// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_parking_a_future_that_holds_its_content;

public class and_the_event_is_redacted : given.a_pending_future_with_content
{
    void Establish() => Redact(_future);

    async Task Because() => await ParkFuture();

    [Fact] void should_report_it_as_no_longer_pending() => _isParked.ShouldBeTrue();
    [Fact] async Task should_remove_the_stored_future() => (await Pending()).Length.ShouldEqual(0);
    [Fact] async Task should_not_keep_it_parked() => (await Parked()).Length.ShouldEqual(0);
    [Fact] async Task should_not_hold_it_as_pending() => (await _grain.GetFutures()).ShouldBeEmpty();
}
