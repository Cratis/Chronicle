// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

/// <summary>
/// MongoDB and SQL sinks apply the differences of a changeset to what they store, so the first write to an instance
/// only the origin has must first put the whole instance in place, or the rehearsal would get a partial instance.
/// </summary>
public class to_an_instance_only_the_origin_has_on_a_sink_applying_differences : given.an_overlay_over_an_origin
{
    ISink _differencesSink;
    List<string> _calls;
    ExpandoObject? _copy;
    EventSequenceNumber _copyWatermark;

    void Establish()
    {
        _calls = [];
        _differencesSink = Substitute.For<ISink>();
        _differencesSink.FindOrDefault(Arg.Any<Key>()).Returns((ExpandoObject?)null);
        _differencesSink.ReplaceIsolated(Arg.Any<Key>(), Arg.Any<ExpandoObject?>(), Arg.Any<EventSequenceNumber>()).Returns(call =>
        {
            _calls.Add("copy");
            _copy = call.ArgAt<ExpandoObject?>(1);
            _copyWatermark = call.ArgAt<EventSequenceNumber>(2);
            return IsolatedReplaceResult.Replaced;
        });
        _differencesSink.ApplyChanges(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>()).Returns(_ =>
        {
            _calls.Add("apply");
            return Enumerable.Empty<FailedPartition>();
        });
        _overlay = new OverlaySink(_differencesSink, _origin, _tombstones);
    }

    async Task Because()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "shipped")), WrittenAt, SinkWriteMode.GuardedUpsert);
    }

    [Fact] void should_copy_the_whole_instance_before_applying_the_change() => _calls.ShouldEqualInOrder(["copy", "apply"]);
    [Fact] void should_copy_the_origin_instance() => ((IDictionary<string, object?>)_copy!)["customerName"].ShouldEqual("first customer");
    [Fact] void should_leave_the_origin_bookkeeping_behind() => ((IDictionary<string, object?>)_copy!).ContainsKey(WellKnownProperties.LastHandledEventSequenceNumber).ShouldBeFalse();
    [Fact] void should_record_the_copy_just_before_the_event_so_the_event_still_advances_it() => _copyWatermark.ShouldEqual(new EventSequenceNumber(WrittenAt - 1));
    [Fact] void should_keep_the_guard_for_the_change() => _differencesSink.Received(1).ApplyChanges(KeyFor("a"), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), WrittenAt, SinkWriteMode.GuardedUpsert);
}
