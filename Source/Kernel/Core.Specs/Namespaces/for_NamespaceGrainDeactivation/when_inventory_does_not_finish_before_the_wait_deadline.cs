// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_inventory_does_not_finish_before_the_wait_deadline : given.active_grains
{
    readonly TaskCompletionSource _pollStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<DetailedGrainStatistic[]> _poll = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _management.GetDetailedGrainStatistics().Returns(
        _ => Task.FromResult(_inventory),
        _ =>
        {
            _pollStarted.SetResult();
            return _poll.Task;
        });

    async Task Because()
    {
        var deactivation = _deactivation.DeactivateGrainsOf("store", "tenant", waitUntilDeactivated: true);
        _clock.Advance(_pollInterval);
        await _pollStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _clock.Advance(_waitTimeout - _pollInterval);
        await deactivation.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_complete_without_waiting_for_the_outstanding_inventory() => _poll.Task.IsCompleted.ShouldBeFalse();
}
