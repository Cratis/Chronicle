// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeEvents;

public class when_generating_a_namespace_of_the_tenth_profile(ITestOutputHelper output) : Specification
{
    readonly Dictionary<string, int> _types = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> _sources = new(StringComparer.Ordinal);
    ShapeCatalog _catalog = null!;
    int[] _contentLengths = null!;
    int _count;
    int _tagged;
    int _namedTagged;
    int _subjects;
    int _defaultSourceTypes;
    int _defaultStreams;
    int _namedStreams;
    bool _positionsAreConsecutive = true;
    bool _occurredIsMonotonic = true;

    void Establish() => _catalog = ShapeCatalog.Generate(ShapeProfiles.Load(ShapeProfiles.Tenth));

    void Because()
    {
        var lengths = new List<int>();
        var occurred = _catalog.Profile.Events.Start;
        var events = new ShapeEvents(_catalog, ShapeEvents.DefaultSeed);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        foreach (var @event in events.ForNamespace(0))
        {
            _positionsAreConsecutive &= @event.Position == (ulong)_count++;
            _occurredIsMonotonic &= @event.Occurred >= occurred;
            occurred = @event.Occurred;
            lengths.Add(@event.Content.Length);
            Count(_types, @event.EventTypeId);
            Count(_sources, @event.EventSourceId);
            _defaultSourceTypes += @event.EventSourceType == "Default" ? 1 : 0;
            _defaultStreams += @event.EventStreamType == "All" && @event.EventStreamId == "Default" ? 1 : 0;
            _namedStreams += @event.EventStreamType != "All" && @event.EventStreamId != "Default" ? 1 : 0;
            _tagged += @event.Tags.Count > 0 ? 1 : 0;
            _namedTagged += @event.NamedTags.Count > 0 ? 1 : 0;
            _subjects += @event.Subject is not null ? 1 : 0;
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        lengths.Sort();
        _contentLengths = [.. lengths];
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"tenth namespace generation: {elapsed.TotalSeconds:F3}s, {allocated} allocated bytes"));
    }

    [Fact] void should_generate_the_profiles_event_count() => _count.ShouldEqual(10_000);
    [Fact] void should_number_positions_from_zero_without_gaps() => _positionsAreConsecutive.ShouldBeTrue();
    [Fact] void should_only_use_catalog_event_types() => _types.Keys.Except(_catalog.EventTypes.Select(type => type.Id), StringComparer.Ordinal).ShouldBeEmpty();
    [Fact] void should_keep_occurred_non_decreasing_from_the_start() => _occurredIsMonotonic.ShouldBeTrue();
    [Fact] void should_skew_event_types() => (_types.Values.OrderDescending().Take((_types.Count + 9) / 10).Sum() * 5 >= _count).ShouldBeTrue();
    [Fact] void should_reuse_event_sources() => (_sources.Count < _count && _sources.Values.Max() > 1).ShouldBeTrue();
    [Fact] void should_mix_default_and_explicit_event_source_types() => (_defaultSourceTypes > 0 && _defaultSourceTypes < _count).ShouldBeTrue();
    [Fact] void should_mix_default_and_named_streams() => (_defaultStreams > 0 && _namedStreams > 0).ShouldBeTrue();
    [Fact] void should_carry_subjects_on_some_events_only() => (_subjects > 0 && _subjects < _count).ShouldBeTrue();

    [Fact]
    void should_tag_about_the_profile_share()
    {
        Assert.InRange((double)_tagged / _count, 0.25, 0.35);
        Assert.InRange((double)_namedTagged / _count, 0.05, 0.15);
    }

    [Fact]
    void should_keep_payloads_within_the_profile_bounds()
    {
        var median = (_contentLengths[(_count - 1) / 2] + _contentLengths[_count / 2]) / 2.0;
        Assert.InRange(median, 512, 2048);
        (_contentLengths[^1] <= 1_048_576).ShouldBeTrue();
    }

    static void Count(Dictionary<string, int> counts, string id) => counts[id] = counts.GetValueOrDefault(id) + 1;
}
