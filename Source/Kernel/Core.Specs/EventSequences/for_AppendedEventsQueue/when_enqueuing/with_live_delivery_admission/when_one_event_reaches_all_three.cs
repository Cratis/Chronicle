// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission;

public class when_one_event_reaches_all_three : given.three_blocked_observers
{
    readonly SortedDictionary<int, AppendedEvent[]> _received = [];
    int _startedBeforeRelease;

    async Task Because()
    {
        await _queue.Enqueue([_event]);
        StartWorkers();
        _startedBeforeRelease = _delivered.Reader.Count;

        var first = await ReadDelivery();
        var second = await ReadDelivery();
        _releases[first.Observer].SetResult();
        var third = await ReadDelivery();

        _received.Add(first.Observer, first.Events);
        _received.Add(second.Observer, second.Events);
        _received.Add(third.Observer, third.Events);
    }

    [Fact] void should_never_deliver_to_more_than_two_at_once() => _peakDeliveries.ShouldBeLessThanOrEqual(2);
    [Fact] void should_hold_the_third_until_one_is_released() => _startedBeforeRelease.ShouldEqual(2);
    [Fact] void should_deliver_to_all_three_after_release() => _received.Values.Select(events => events.Single()).ShouldEqual([_event, _event, _event]);

    Task<(int Observer, AppendedEvent[] Events)> ReadDelivery() =>
        _delivered.Reader.ReadAsync().AsTask().WaitAsync(CompletionTimeout, TimeProvider.System);
}
