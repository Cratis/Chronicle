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

public class when_windowing_a_histogram_with_named_tags : Specification
{
    static readonly DateTimeOffset _from = new(2026, 5, 6, 11, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _to = new(2026, 5, 6, 12, 34, 0, TimeSpan.Zero);
    readonly TimerClock _clock = new();
    IEventSequenceStorage _eventSequence;
    IStorage _storage;
    SequenceHistogramWindow _result;

    void Establish()
    {
        _clock.Advance(_to - DateTimeOffset.UnixEpoch);
        _storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var eventStoreNamespace = Substitute.For<IEventStoreNamespaceStorage>();
        _eventSequence = Substitute.For<IEventSequenceStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(eventStoreNamespace);
        eventStoreNamespace.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequence);
        _eventSequence.GetHistogram(Arg.Any<HistogramResolution>(), Arg.Any<EventSequenceQueryCriteria>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    async Task Because() => _result = await SequenceHistogramWindow.WindowedSequenceHistogramWithNamedTags(
        _storage,
        Options.Create(new ChronicleOptions { Histograms = new() { MaximumBuckets = 2 } }),
        _clock,
        "store",
        "namespace",
        "log",
        [new("account", ["one"])],
        resolution: "hour");

    [Fact] void should_report_that_the_window_was_clamped() => _result.WasClamped.ShouldBeTrue();
    [Fact] void should_report_the_effective_window() => (_result.EffectiveFrom, _result.EffectiveTo).ShouldEqual((_from, _to));
    [Fact] async Task should_search_the_effective_window_with_the_named_tag() => await _eventSequence.Received(1).GetHistogram(
        HistogramResolution.Hour,
        Arg.Is<EventSequenceQueryCriteria>(criteria =>
            criteria.OccurredFrom == _from && criteria.OccurredTo == _to &&
            criteria.NamedTags.Single().Name.Value == "account" &&
            criteria.NamedTags.Single().Values.Single() == "one"),
        Arg.Any<TimeSpan?>(),
        Arg.Any<CancellationToken>());
}
