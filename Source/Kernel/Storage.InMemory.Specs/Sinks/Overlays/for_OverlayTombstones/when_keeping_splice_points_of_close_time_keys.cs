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
    static readonly Key _first = new(new TimeOnly(23, 59, 0), ArrayIndexers.NoIndexers);
    static readonly Key _second = new(new TimeOnly(23, 59, 30), ArrayIndexers.NoIndexers);
    static readonly Key _fromBefore = new(new TimeOnly(12, 30, 15), ArrayIndexers.NoIndexers);
    OverlayTombstones _tombstones;

    async Task Establish()
    {
        var storage = new BranchTombstoneStorage();
        _tombstones = new(storage, _suffix, _container);
        await storage.SetSplicePoint(_suffix, _container, "12:30", 7UL);
    }

    async Task Because()
    {
        await _tombstones.RecordSplicePoint(_first, 5UL);
        await _tombstones.RecordSplicePoint(_second, 6UL);
    }

    [Fact] async Task should_keep_the_splice_point_of_the_first() => (await _tombstones.SplicePointOf(_first)).ShouldEqual((EventSequenceNumber)5UL);
    [Fact] async Task should_keep_the_splice_point_of_the_second() => (await _tombstones.SplicePointOf(_second)).ShouldEqual((EventSequenceNumber)6UL);
    [Fact] async Task should_find_one_recorded_before_under_the_default_text() => (await _tombstones.SplicePointOf(_fromBefore)).ShouldEqual((EventSequenceNumber)7UL);
}
