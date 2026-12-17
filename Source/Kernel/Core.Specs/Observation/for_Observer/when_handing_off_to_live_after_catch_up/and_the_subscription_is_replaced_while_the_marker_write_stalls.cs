// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_subscription_is_replaced_while_the_marker_write_stalls : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly for_Observer.given.blockable_observer_state_write _write = new();

    public and_the_subscription_is_replaced_while_the_marker_write_stalls() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish() => _log.Add(EventAt(11));

    async Task Because()
    {
        var limit = TimeSpan.FromSeconds(5);
        var subscription = await _observer.GetSubscription();
        await Conclude().WaitAsync(limit, TimeProvider.System);
        _write.Block = true;
        var timer = _silo.TimerRegistry.FireAllAsync();
        try
        {
            await _write.Writing.Task.WaitAsync(limit, TimeProvider.System);
            _observer.SetSubscription(subscription with { Filters = new(["different"]) });
        }
        finally
        {
            _write.Block = false;
            _write.Release.SetResult();
        }

        await timer.WaitAsync(limit, TimeProvider.System);
    }

    [Fact] void should_not_deliver_for_the_replaced_subscription() => _delivered.ShouldBeEmpty();
}
