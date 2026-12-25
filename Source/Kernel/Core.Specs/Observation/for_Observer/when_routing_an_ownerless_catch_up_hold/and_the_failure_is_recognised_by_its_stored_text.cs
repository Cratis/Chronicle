// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// The text identifies the failure once it is stored. With another text, failures that are already stored become retryable.
/// </summary>
public class and_the_failure_is_recognised_by_its_stored_text : given.an_observer_with_a_stored_catch_up_hold
{
    Task Establish() => RestoreStoredHold(null);

    Task Because() => RouteAndSettle();

    [Fact] void should_never_change_the_text() => _failedPartitionsStorage.State.Partitions.Single().LastAttempt.Messages.ShouldContainOnly(given.lost_catch_up.StoredText);
}
