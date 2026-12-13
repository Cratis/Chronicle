// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchHistoryEntry;

public class when_getting_the_history_of_a_branch : Specification
{
    static readonly DateTimeOffset _occurred = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    IEventSequenceStorage _system;
    IStorage _storage;
    BranchHistoryEntry[] _history;

    void Establish()
    {
        dynamic content = new ExpandoObject();
        content.mergedEvents = 2;
        var merged = AppendedEvent.EmptyWithEventType(new EventType("BranchMerged", EventTypeGeneration.First)) with { Content = content };
        merged = merged with { Context = merged.Context with { SequenceNumber = 7UL, Occurred = _occurred } };

        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([merged]);
        _system = Substitute.For<IEventSequenceStorage>();
        _system.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>()).Returns(cursor);

        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        @namespace.GetEventSequence(EventSequenceId.System).Returns(_system);
        var eventStore = Substitute.For<IEventStoreStorage>();
        eventStore.GetNamespace("tenant-a").Returns(@namespace);
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStore("shop").Returns(eventStore);
    }

    async Task Because() => _history = [.. await BranchHistoryEntry.GetBranchHistory("shop", BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, "Simulation", "run-1", _storage)];

    [Fact] void should_read_the_lifecycle_events_the_catalog_appended_for_it() => _system.Received(1).GetFromSequenceNumber(EventSequenceNumber.First, new EventSourceId("Simulation/run-1"));
    [Fact] void should_name_the_event() => _history[0].EventType.ShouldEqual("BranchMerged");
    [Fact] void should_carry_the_sequence_number() => _history[0].SequenceNumber.ShouldEqual(7UL);
    [Fact] void should_carry_when_it_occurred() => _history[0].Occurred.ShouldEqual(_occurred);
    [Fact] void should_carry_the_content() => _history[0].Content.ShouldEqual("{\"mergedEvents\":2}");
}
