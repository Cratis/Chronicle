// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class to_an_instance_the_rehearsal_already_has : given.an_overlay_over_an_origin
{
    ISink _ownSink;

    void Establish()
    {
        _ownSink = Substitute.For<ISink>();
        _ownSink.FindOrDefault(Arg.Any<Key>()).Returns(new ExpandoObject());
        _ownSink.ApplyChanges(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(Enumerable.Empty<FailedPartition>());
        _overlay = new OverlaySink(_ownSink, _origin, _tombstones);
    }

    async Task Because()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "shipped")), WrittenAt);
    }

    [Fact] void should_not_copy_it_again() => _ownSink.DidNotReceive().ReplaceIsolated(Arg.Any<Key>(), Arg.Any<ExpandoObject?>(), Arg.Any<EventSequenceNumber>());
    [Fact] void should_apply_the_change() => _ownSink.Received(1).ApplyChanges(KeyFor("a"), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), WrittenAt, SinkWriteMode.Always);
}
