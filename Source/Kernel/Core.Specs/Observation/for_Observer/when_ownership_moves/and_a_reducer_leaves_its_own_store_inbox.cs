// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_reducer_leaves_its_own_store_inbox : a_move_from_an_inbox
{
    protected override ObserverType ObserverTypeToSubscribe => ObserverType.Reducer;

    [Fact] async Task should_keep_the_position_of_the_other_namespace() => (await _other.Get(_observerId)).NextEventSequenceNumber.ShouldNotEqual((EventSequenceNumber)101UL);
}
