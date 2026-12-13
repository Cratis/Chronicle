// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Patterns;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Patterns.for_PatternCaptureSubscriber.when_observing_events;

/// <summary>
/// A page settles each partition on its own: a partition whose events cannot be read for features fails alone,
/// the others in the page are mined and acknowledged up to their last event.
/// </summary>
public class and_a_page_has_a_failing_partition : given.a_pattern_capture_subscriber
{
    static readonly PatternGroupingKey _scope = "some.user";
    static readonly Key _good = new("good", ArrayIndexers.NoIndexers);
    static readonly Key _bad = new("bad", ArrayIndexers.NoIndexers);

    ObserverPageResult _result;
    IEnumerable<EventFeatures> _mined;

    void Establish()
    {
        var bad = EventAt(43UL, _scope);
        _extractor.Extract(bad).Returns(_ => throw new Exception("cannot extract"));
        _page = [new(_good, [EventAt(42UL, _scope), EventAt(44UL, _scope)]), new(_bad, [bad])];
        _miner.Mine(Arg.Do<IEnumerable<EventFeatures>>(features => _mined = features.ToArray())).Returns(Task.CompletedTask);
    }

    IReadOnlyList<ObserverPartitionBatch> _page;

    async Task Because() => _result = await _subscriber.OnNextPartitions(_page, new ObserverSubscriberContext(null));

    [Fact] void should_acknowledge_the_good_partition_up_to_its_last_event() => _result.Results[_good].LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)44UL);
    [Fact] void should_answer_ok_for_the_good_partition() => _result.Results[_good].State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_fail_the_bad_partition() => _result.Results[_bad].State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_mine_only_the_good_partitions_events() => _mined.Count().ShouldEqual(2);
}
