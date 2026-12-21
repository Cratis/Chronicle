// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_pending_event_is_a_tombstone : given.a_capturer
{
    void Establish()
    {
        EventTypeId id = "ItemChanged";
        var eventTypes = new Dictionary<EventTypeId, EventType> { [id] = new(id, EventTypeGeneration.First, Tombstone: true) };
        _observations[PendingId] = new CapturePendingCycle(Guid.NewGuid(), eventTypes).Create(
            Baseline,
            _capture.Declaration,
            [new CaptureObservedItem(ItemKey, Item("active").ToJsonString())]);
    }

    async Task Because() => await Start();

    [Fact] void should_append_a_tombstone() => _appends.Single().Events.Single().EventType.Tombstone.ShouldBeTrue();
}
