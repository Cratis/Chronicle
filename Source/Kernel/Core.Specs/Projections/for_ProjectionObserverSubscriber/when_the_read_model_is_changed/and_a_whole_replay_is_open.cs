// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Xunit.Sdk;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

public class and_a_whole_replay_is_open : given.a_replay_with_a_changed_destination
{
    ObserverSubscriberResult _delivery;
    (string? Owner, string? Replacement) _afterReplayDelivery;
    (BulkWindowId? Window, bool Drained, bool Promoted) _close;
    (ObserverSubscriberState State, string? Replacement) _lateDelivery;
    string? _promotedValue;
    (ObserverSubscriberState State, string? Owner, string? Replacement) _afterNormalDelivery;

    async Task Establish()
    {
        var admission = await _handler.BeginReplayFor(_replay).WaitAsync(_timeout, TimeProvider.System);
        admission.IsSuccess.ShouldBeTrue();

        var first = await Deliver("before-announcement", 42);
        if (first.State != ObserverSubscriberState.Ok)
        {
            throw new XunitException($"First replay page returned {first.State}:{Environment.NewLine}{string.Join(Environment.NewLine, first.ExceptionMessages)}{Environment.NewLine}{first.ExceptionStackTrace}");
        }

        ReadValue(_ownerSink).ShouldEqual("before-announcement");
        var ownerPrimary = await _ownerSink.FindInPrimaryOrDefault(_key.EventSourceId).WaitAsync(_timeout, TimeProvider.System);
        ownerPrimary.ShouldBeNull();

        await ChangeReadModel();
    }

    async Task Because()
    {
        _delivery = await Deliver("after-announcement", 43);
        _afterReplayDelivery = (ReadValue(_ownerSink), ReadValue(_replacementSink));

        // Without the local owner neither the current registry nor its draining bindings can route these calls.
        _manager.Clear();
        var checkpoint = await _handler.FlushFor(_replay).WaitAsync(_timeout, TimeProvider.System);
        var drain = await _handler.FlushReplayFor(_replay).WaitAsync(_timeout, TimeProvider.System);
        var late = await Deliver("too-late", 44);
        _lateDelivery = (late.State, ReadValue(_replacementSink));

        var promotion = await _handler.EndReplayFor(_replay).WaitAsync(_timeout, TimeProvider.System);
        _close = (checkpoint.WindowId, drain.IsSuccess, promotion.IsSuccess);
        var primary = await _ownerSink.FindInPrimaryOrDefault(_key.EventSourceId).WaitAsync(_timeout, TimeProvider.System);
        _promotedValue = primary is null ? null : (string?)((IDictionary<string, object?>)primary)[ValueProperty];

        var next = await Deliver("live", 45, replay: false);
        _afterNormalDelivery = (next.State, ReadValue(_ownerSink), ReadValue(_replacementSink));
    }

    [Fact] void should_acknowledge_the_page() => _delivery.State.ShouldEqual(ObserverSubscriberState.Ok);

    [Fact] void should_deliver_only_to_the_open_replay() => _afterReplayDelivery.ShouldEqual(("after-announcement", null));

    [Fact]
    void should_flush_drain_and_promote_the_owner_after_the_registry_has_been_cleared()
    {
        _close.ShouldEqual((_ownerSink.WindowId, true, true));
        (_ownerSink.Drains, _replacementSink.Drains, _promotedValue).ShouldEqual((1, 0, "after-announcement"));
        _lateDelivery.ShouldEqual((ObserverSubscriberState.Failed, null));
    }

    [Fact] void should_adopt_the_pending_announcement_on_the_next_normal_page() =>
        _afterNormalDelivery.ShouldEqual((ObserverSubscriberState.Ok, "after-announcement", "live"));
}
