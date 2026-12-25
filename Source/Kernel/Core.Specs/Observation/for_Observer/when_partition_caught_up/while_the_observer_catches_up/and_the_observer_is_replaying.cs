// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

/// <summary>
/// A replay of the observer covers every partition, so none may be left out of it.
/// </summary>
public class and_the_observer_is_replaying : given.a_partition_with_its_own_catch_up
{
    IEnumerable<Key> _leftOut = [];

    void Establish() => _stateStorage.State = _stateStorage.State with { IsReplaying = true };

    async Task Because() => _leftOut = [.. await _observer.GetFailedPartitionKeys()];

    [Fact] void should_not_leave_the_partition_out() => _leftOut.ShouldNotContain(_waitingPartition);
}
