// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlayTombstones;

public class when_the_sink_changes_how_it_keeps_times_of_day : Specification
{
    static readonly BranchSuffix _suffix = BranchSuffix.For(new RehearsalName("Staging"));
    static readonly ReadModelContainerName _container = "orders";
    static readonly TimeOnly _time = new(12, 30, 15);
    static readonly Key _key = new(_time, ArrayIndexers.NoIndexers);
    static readonly string _asDate = $"~t1:{_time.Ticks}";
    static readonly string _asText = $"~t2:{_time.Ticks}";
    ISink _sink;
    OverlayTombstones _tombstones;
    OverlayTombstones _replay;
    string _before;
    string _replayBefore;
    bool _removedAfter;

    async Task Establish()
    {
        _sink = Substitute.For<ISink>();
        _sink.KeptTime(Arg.Any<object>()).Returns(call => ((TimeOnly)call[0]).Ticks);
        _sink.KeepsTimeOfDayAsText.Returns(false);
        var storage = new BranchTombstoneStorage();
        await storage.Add(_suffix, _container, _asText);
        _tombstones = new OverlayTombstones(storage, _suffix, _container).KeptBy(_sink);
        _replay = _tombstones.ForReplay();
        _before = _tombstones.TextOf(_key);
        _replayBefore = _replay.TextOf(_key);
    }

    async Task Because()
    {
        _sink.KeepsTimeOfDayAsText.Returns(true);
        _removedAfter = await _tombstones.IsRemoved(_key);
    }

    [Fact] void should_start_with_the_text_of_a_date() => _before.ShouldEqual(_asDate);
    [Fact] void should_start_the_replay_with_the_text_of_a_date() => _replayBefore.ShouldEqual(_asDate);
    [Fact] void should_follow_the_sink() => _tombstones.TextOf(_key).ShouldEqual(_asText);
    [Fact] void should_follow_the_sink_in_the_replay() => _replay.TextOf(_key).ShouldEqual(_asText);
    [Fact] void should_find_what_was_recorded_by_the_exact_text() => _removedAfter.ShouldBeTrue();
}
