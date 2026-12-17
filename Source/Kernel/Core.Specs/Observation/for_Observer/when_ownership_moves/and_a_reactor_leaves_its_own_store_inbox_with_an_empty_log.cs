// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_reactor_leaves_its_own_store_inbox_with_an_empty_log : a_move_from_an_inbox
{
    protected override EventSequenceNumber LogTail => EventSequenceNumber.Unavailable;

    [Fact] async Task should_discard_the_inherited_inbox_cursor() => (await _other.Get(_observerId)).NextEventSequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] async Task should_discard_the_inherited_last_handled_event() => (await _other.Get(_observerId)).LastHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
