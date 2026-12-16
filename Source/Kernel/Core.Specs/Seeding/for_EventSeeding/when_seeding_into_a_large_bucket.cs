// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Seeding;

namespace Cratis.Chronicle.Seeding.for_EventSeeding;

/// <summary>
/// A bucket already holds 20000 identical-type entries from many sources; seeding the same entries again appends nothing,
/// and a repeated entry beyond the count already seeded is appended once.
/// </summary>
public class when_seeding_into_a_large_bucket : given.an_event_seeding_grain
{
    const int Existing = 20000;
    List<SeedingEntry> _offered;

    void Establish()
    {
        var seeded = Enumerable.Range(0, Existing).Select(i => new SeededEventEntry($"source-{i % 50}", "test-event-type", $"{{\"value\":{i}}}", null)).ToList();
        _state.State.ByEventType["test-event-type"] = seeded;
        foreach (var group in seeded.GroupBy(_ => _.EventSourceId)) _state.State.ByEventSource[group.Key] = group.ToList();

        _offered = [.. seeded.Select(_ => new SeedingEntry(_.EventSourceId, _.EventTypeId, _.Content, null))];

        // One more than was seeded of the first entry: a second real event with the same payload.
        _offered.Add(_offered[0]);
    }

    async Task Because() => await _grain.Seed(_offered);

    [Fact]
    void should_append_only_the_event_beyond_the_count_already_seeded() => _eventSequence.Received(1).AppendMany(
        Arg.Is<IEnumerable<EventToAppend>>(_ => _.Count() == 1),
        Arg.Any<CorrelationId>(),
        Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(),
        Arg.Any<Concepts.Identities.Identity>(),
        Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScopes>());
}
