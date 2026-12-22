// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Seeding.for_EventSeeding.when_the_append_of_a_seeded_batch_fails;

/// <summary>
/// The second batch fails with an exception. The next run must offer only what was not appended, and what the first
/// run appended must have been persisted by that run, because the grain can be deactivated between the two.
/// </summary>
public class and_seeding_runs_again : given.an_event_seeding_grain
{
    const int NumberOfEntries = 150;

    readonly List<string[]> _offered = [];
    IEnumerable<SeedingEntry> _entries;
    int _writesByTheFirstRun;

    void Establish()
    {
        _entries = Enumerable.Range(0, NumberOfEntries).Select(AnEntry).ToArray();
        AppendManyReturns(call => call == 1 ? throw new AppendFailed() : ASuccessfulResult());
        _eventSequence
            .When(_ => _.AppendMany(
                Arg.Any<IEnumerable<EventToAppend>>(),
                Arg.Any<CorrelationId>(),
                Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(),
                Arg.Any<Concepts.Identities.Identity>(),
                Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScopes>()))
            .Do(call => _offered.Add(call.Arg<IEnumerable<EventToAppend>>().Select(_ => _.EventSourceId.Value).ToArray()));
    }

    async Task Because()
    {
        await Catch.Exception(() => _grain.SeedWithResult(_entries));
        _writesByTheFirstRun = _state.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(_state.WriteStateAsync));
        await _grain.SeedWithResult(_entries);
    }

    [Fact] void should_persist_the_first_batch_before_the_next_run() => _writesByTheFirstRun.ShouldEqual(1);
    [Fact] void should_offer_only_the_failed_batch_again() => _offered[2].ShouldContainOnly(_offered[1]);
    [Fact] void should_append_three_times_in_total() => _offered.Count.ShouldEqual(3);
    [Fact] void should_record_every_entry_once() => TrackedByEventType.Count().ShouldEqual(NumberOfEntries);

    class AppendFailed() : Exception("the append failed");
}
