// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Sequences.for_SequenceHistogramWindow;

public class when_applying_the_bucket_budget
{
    [Theory]
    [InlineData("hour", null, null, "2026-05-06T11:00:00Z", "2026-05-06T12:34:00Z", true)]
    [InlineData("month", "2024-01-01T00:00:00Z", "2026-05-01T00:00:00Z", "2026-03-01T00:00:00Z", "2026-05-01T00:00:00Z", true)]
    [InlineData("hour", "2026-05-06T10:45:00Z", "2026-05-06T12:00:00Z", "2026-05-06T10:45:00Z", "2026-05-06T12:00:00Z", false)]
    async Task should_report_and_search_the_effective_window(string resolution, string? from, string? to, string effectiveFrom, string effectiveTo, bool wasClamped)
    {
        var clock = new TimerClock();
        clock.Advance(Parse("2026-05-06T12:34:00Z") - DateTimeOffset.UnixEpoch);
        var storage = Substitute.For<IStorage>();
        var sequence = storage.GetEventStore((EventStoreName)"store").GetNamespace((EventStoreNamespaceName)"default").GetEventSequence((EventSequenceId)"event-log");
        sequence.GetHistogram(Arg.Any<HistogramResolution>(), Arg.Any<EventSequenceQueryCriteria>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>()).Returns([]);
        var options = Options.Create(new ChronicleOptions { Histograms = new() { MaximumBuckets = 2 } });

        var result = await SequenceHistogramWindow.WindowedSequenceHistogram(
            storage,
            options,
            clock,
            "store",
            "default",
            "event-log",
            resolution,
            occurredFrom: from is null ? null : Parse(from),
            occurredTo: to is null ? null : Parse(to));

        result.EffectiveFrom.ShouldEqual(Parse(effectiveFrom));
        result.EffectiveTo.ShouldEqual(Parse(effectiveTo));
        result.WasClamped.ShouldEqual(wasClamped);
        await sequence.Received(1).GetHistogram(
            SequenceHistogramBucket.ParseResolution(resolution),
            Arg.Is<EventSequenceQueryCriteria>(criteria => criteria.OccurredFrom == result.EffectiveFrom && criteria.OccurredTo == result.EffectiveTo),
            Arg.Any<TimeSpan?>(),
            Arg.Any<CancellationToken>());
    }

    static DateTimeOffset Parse(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}
