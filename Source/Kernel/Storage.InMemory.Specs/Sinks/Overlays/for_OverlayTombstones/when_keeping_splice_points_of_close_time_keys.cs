// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlayTombstones;

public class when_keeping_splice_points_of_close_time_keys : Specification
{
    static readonly BranchSuffix _suffix = BranchSuffix.For(new RehearsalName("Staging"));
    static readonly ReadModelContainerName _container = "orders";
    static readonly TimeOnly _recorded = new(23, 59, 30);
    static readonly TimeOnly _keptExactly = new(12, 30, 15);
    static readonly TimeOnly _sharingItsText = new(12, 30, 45);
    BranchTombstoneStorage _storage;
    OverlayTombstones _tombstones;
    EventSequenceNumber? _exactBefore;
    EventSequenceNumber? _sharedBefore;

    async Task Establish()
    {
        _storage = new();
        _tombstones = new(_storage, _suffix, _container);
        await _storage.SetSplicePoint(_suffix, _container, "12:30", 7UL);
        await _storage.SetSplicePoint(_suffix, _container, Exact(_keptExactly), 9UL);
    }

    async Task Because()
    {
        _exactBefore = await _tombstones.SplicePointOf(KeyOf(_keptExactly));
        _sharedBefore = await _tombstones.SplicePointOf(KeyOf(_sharingItsText));
        await _tombstones.RecordSplicePoint(KeyOf(_recorded), 5UL);
        await _tombstones.RecordSplicePoint(KeyOf(_keptExactly), 11UL);
    }

    [Fact] void should_prefer_the_exact_one_a_later_kernel_recorded() => _exactBefore.ShouldEqual((EventSequenceNumber)9UL);
    [Fact] void should_find_one_recorded_under_the_default_text() => _sharedBefore.ShouldEqual((EventSequenceNumber)7UL);
    [Fact] async Task should_record_under_the_text_earlier_kernels_look_for() => (await Stored("23:59")).ShouldEqual((EventSequenceNumber)5UL);
    [Fact] async Task should_not_add_an_exact_one() => (await Stored(Exact(_recorded))).ShouldBeNull();
    [Fact] async Task should_find_the_recorded_one() => (await _tombstones.SplicePointOf(KeyOf(_recorded))).ShouldEqual((EventSequenceNumber)5UL);
    [Fact] async Task should_keep_an_exact_one_already_there_up_to_date() => (await Stored(Exact(_keptExactly))).ShouldEqual((EventSequenceNumber)11UL);
    [Fact] async Task should_keep_the_default_one_beside_it_up_to_date() => (await Stored("12:30")).ShouldEqual((EventSequenceNumber)11UL);

    static Key KeyOf(TimeOnly time) => new(time, ArrayIndexers.NoIndexers);

    static string Exact(TimeOnly time) => $"~t1:{time.Ticks}";

    Task<EventSequenceNumber?> Stored(string text) => _storage.GetSplicePoint(_suffix, _container, text);
}
