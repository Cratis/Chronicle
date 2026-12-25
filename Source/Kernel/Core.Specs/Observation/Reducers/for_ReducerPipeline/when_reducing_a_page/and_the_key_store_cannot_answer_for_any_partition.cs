// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Memory;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page;

/// <summary>
/// The first page learns how large the states are, so the page that is held has reserved memory to give back.
/// </summary>
public class and_the_key_store_cannot_answer_for_any_partition : given.a_page_of_stored_states
{
    MemoryBudget _budget;
    long _reservedWhileReleasing;

    async Task Because()
    {
        await ReduceThePage();
        _reducerCalls.Clear();
        _sink.Writes.Clear();
        _sink.Calls.Clear();

        _whenAReleaseFails = () => _reservedWhileReleasing = _budget.Reserved;
        FailToReleaseTheStateOf(Partitions);
        await ReduceThePage();
    }

    [Fact] void should_not_call_the_client() => _reducerCalls.ShouldBeEmpty();
    [Fact] void should_write_nothing() => _sink.Writes.ShouldBeEmpty();
    [Fact] void should_fail_every_partition_for_the_unavailable_content() => Partitions.Select(ResultFor).ShouldEachConformTo(_ => _.Kind == FailureKind.ProtectedContentUnavailable);
    [Fact] void should_have_reserved_memory() => _reservedWhileReleasing.ShouldBeGreaterThan(0L);
    [Fact] void should_give_the_memory_back() => _budget.Reserved.ShouldEqual(0L);
    [Fact] void should_clear_what_was_prefetched() => _sink.Calls[^1].ShouldEqual(nameof(_sink.ClearPrefetchPage));

    protected override ReducerMemoryGate? CreateMemoryGate()
    {
        _budget = new MemoryBudget(() => 100_000_000);
        return new(Options.Create(new ChronicleOptions { Memory = new() { MinimumReservationBytes = 1, ReducerCostMultiplier = 4 } }), _budget);
    }
}
