// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Sequences.for_SequenceHistogramWindow;

public class when_the_aggregation_exceeds_its_time_budget : Specification
{
    readonly TimerClock _clock = new();
    IStorage _storage;
    CancellationToken _storageCancellation;
    Exception _failure;

    void Establish()
    {
        _storage = Substitute.For<IStorage>();
        var sequence = _storage.GetEventStore((EventStoreName)"store").GetNamespace((EventStoreNamespaceName)"default").GetEventSequence((EventSequenceId)"event-log");
        sequence.GetHistogram(Arg.Any<HistogramResolution>(), Arg.Any<EventSequenceQueryCriteria>(), TimeSpan.FromSeconds(2), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _storageCancellation = call.Arg<CancellationToken>();
                return new TaskCompletionSource<IEnumerable<HistogramBucket>>().Task;
            });
    }

    async Task Because()
    {
        var options = Options.Create(new ChronicleOptions { Histograms = new() { TimeoutSeconds = 2 } });
        var query = SequenceHistogramWindow.WindowedSequenceHistogram(_storage, options, _clock, "store", "default", "event-log");
        _clock.Advance(TimeSpan.FromSeconds(2));
        using var safety = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        safety.CancelAfter(TimeSpan.FromSeconds(5));
        _failure = await Catch.Exception(async () => await query.WaitAsync(safety.Token));
    }

    [Fact] void should_fail_the_query_on_timeout() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_cancel_the_storage_aggregation() => _storageCancellation.IsCancellationRequested.ShouldBeTrue();
}
