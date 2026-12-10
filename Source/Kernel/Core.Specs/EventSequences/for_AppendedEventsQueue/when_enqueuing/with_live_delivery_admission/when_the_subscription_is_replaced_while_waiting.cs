// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.given;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission;

public class when_the_subscription_is_replaced_while_waiting : a_queue_verifying_live_gaps
{
    readonly TaskCompletionSource _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _permit = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override ILiveDeliveryAdmission LiveDeliveryAdmission { get; } = Substitute.For<ILiveDeliveryAdmission>();

    void Establish()
    {
        var missing = MatchingAt(103);
        _history = [missing with { Context = missing.Context with { Tags = [new("replacement")] } }];
        LiveDeliveryAdmission.WaitAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            _waiting.TrySetResult();
            return _permit.Task.WaitAsync(call.Arg<CancellationToken>());
        });
    }

    async Task Because()
    {
        await _queue.Enqueue([MatchingAt(105)]);
        await _waiting.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _queue.Subscribe(_observerKey, [_eventType], new(["replacement"]));
        _permit.SetResult();
        await _queue.AwaitQueueDepletion();
    }

    [Fact] void should_not_dispatch_the_stale_batch_past_the_replacements_missing_event() => _handledEvents.ShouldEqual(0);
    [Fact] async Task should_remove_the_replacement_from_live_delivery_for_catch_up() => (await _queue.GetSubscriptions()).ShouldBeEmpty();
}
