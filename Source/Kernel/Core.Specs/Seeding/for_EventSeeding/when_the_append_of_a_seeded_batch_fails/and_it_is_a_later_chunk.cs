// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Seeding.for_EventSeeding.when_the_append_of_a_seeded_batch_fails;

/// <summary>
/// An append can fail with an exception instead of a refusal. What was appended before it must still be recorded,
/// or it is appended again the next time the seeds are offered.
/// </summary>
public class and_it_is_a_later_chunk : given.an_event_seeding_grain
{
    const int NumberOfEntries = 150;

    Exception _error;

    void Establish() => AppendManyReturns(call => call == 1 ? throw new AppendFailed() : ASuccessfulResult());

    async Task Because() => _error = await Catch.Exception(() => _grain.SeedWithResult(Enumerable.Range(0, NumberOfEntries).Select(AnEntry)));

    [Fact] void should_let_the_caller_know() => _error.ShouldBeOfExactType<AppendFailed>();
    [Fact] void should_persist_what_was_appended() => _state.Received(1).WriteStateAsync();
    [Fact] void should_record_only_the_entries_of_the_chunk_that_was_appended() => TrackedByEventType.Count().ShouldEqual(100);

    class AppendFailed() : Exception("the append failed");
}
