// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_requesting_deactivation_and_the_inventory_does_not_finish_in_time : given.active_grains
{
    readonly TaskCompletionSource<DetailedGrainStatistic[]> _inventoryResult = new();
    Exception _error;

    void Establish() => _management.GetDetailedGrainStatistics().Returns(_inventoryResult.Task);

    async Task Because()
    {
        var request = _deactivation.RequestDeactivationOf("store", "tenant", _waitTimeout);
        _clock.Advance(_waitTimeout);
        _error = await Catch.Exception(() => request.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));

        // Continuations run inline, so anything the late inventory would trigger happens before SetResult returns.
        _inventoryResult.SetResult(_inventory);
    }

    [Fact] void should_fail_the_request() => (_error is NamespaceGrainInventoryTimedOut).ShouldBeTrue();
    [Fact] async Task should_not_request_deactivation_once_the_late_inventory_arrives() => await _matchingGrain.DidNotReceive().DeactivateOnIdle();
}
