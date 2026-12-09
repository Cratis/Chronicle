// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_waiting_until_deactivated : given.active_grains
{
    bool _wasWaiting;

    void Establish() => _management.GetDetailedGrainStatistics().Returns(
        _ => Task.FromResult(_inventory),
        _ => Task.FromResult(Array.Empty<DetailedGrainStatistic>()));

    async Task Because()
    {
        var deactivation = _deactivation.DeactivateGrainsOf("store", "tenant", waitUntilDeactivated: true);
        _wasWaiting = !deactivation.IsCompleted;
        _clock.Advance(_pollInterval);
        await deactivation.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_wait_if_activations_remain() => _wasWaiting.ShouldBeTrue();
    [Fact] async Task should_complete_after_the_matching_activations_disappear() => await _management.Received(2).GetDetailedGrainStatistics();
}
