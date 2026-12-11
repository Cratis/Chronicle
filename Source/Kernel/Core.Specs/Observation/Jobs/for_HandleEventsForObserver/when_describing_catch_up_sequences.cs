// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver;

public class when_describing_catch_up_sequences : Specification
{
    static AppendedEvent[] Events(int count) => [.. Enumerable.Range(1, count).Select(sequence => AppendedEvent.EmptyWithEventSequenceNumber((ulong)sequence))];

    [Fact]
    void should_list_every_sequence_of_a_small_batch() => HandleEventsForObserver.SequencesOf(Events(10)).ShouldEqual("10 [1,2,3,4,5,6,7,8,9,10]");

    [Fact]
    void should_bound_a_large_batch_to_its_count_and_first_and_last_five() => HandleEventsForObserver.SequencesOf(Events(1000)).ShouldEqual("1000 [first 1,2,3,4,5 ... last 996,997,998,999,1000]");

    [Fact]
    void should_describe_an_empty_batch() => HandleEventsForObserver.SequencesOf([]).ShouldEqual("0 []");
}
