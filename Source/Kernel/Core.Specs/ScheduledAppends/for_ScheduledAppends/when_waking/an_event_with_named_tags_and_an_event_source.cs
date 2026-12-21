// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_event_with_named_tags_and_an_event_source : given.a_scheduled_appends_grain
{
    EventToAppend _appended;

    async Task Establish()
    {
        await Schedule(_now.AddDays(14), Event() with
        {
            NamedTags = [new NamedTag(new TagName("region"), "north")],
            EventSource = new EventSourceName("ShoppingCart")
        });
        _clock.Now = _now.AddDays(14);
        _sequence
            .AppendWithIdempotencyKey(Arg.Do<EventToAppend>(_ => _appended = _), Arg.Any<IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), _causedBy, Arg.Any<ConcurrencyScope>())
            .Returns(_ => Appended());
    }

    async Task Because() => await _grain.Wake();

    [Fact]
    void should_append_with_the_named_tags()
    {
        var tag = _appended.NamedTags.Single();
        (tag.Name.Value, tag.Value).ShouldEqual(("region", "north"));
    }

    [Fact] void should_append_through_the_named_event_source() => (_appended.EventSource?.Value).ShouldEqual("ShoppingCart");
}
