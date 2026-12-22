// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_Verdict;

/// <summary>
/// Specifies that only distinct logged events contribute to the reducer model.
/// </summary>
public class when_the_reducer_receives_redelivery : given.a_snapshot
{
    [Fact]
    void should_count_a_redelivery_once_without_dropping_other_deliveries()
    {
        var reducer = new ChaosReducer();
        var first = new ChaosEvent("one", DateTimeOffset.UnixEpoch, 7);
        var second = new ChaosEvent("two", DateTimeOffset.UnixEpoch, 5);
        var firstDelivery = EventContext.Empty with { SequenceNumber = new(0) };
        var secondDelivery = firstDelivery with { SequenceNumber = new(1) };
        var model = reducer.Reduce(first, null, firstDelivery);
        model = reducer.Reduce(second, model, secondDelivery);
        model = reducer.Reduce(first, model, firstDelivery);
        var result = Verdict.Compare(Input with
        {
            Ledger = [..Input.Ledger, new("two", "source", 5, "acked")],
            Events = [..Input.Events, new("two", "source", 1, 5)],
            Observers = [new("observer", 1, true)],
            Projections = [new("source", 2, 12)],
            Reductions = [new("source", model.Count, model.Sum)],
            SideLedger = [..Input.SideLedger, "two"]
        });

        Assert.Equal(0, result.ExitCode);
    }
}
