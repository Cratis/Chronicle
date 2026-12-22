// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Testing.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_DecisionReadsForTesting;

public class when_a_child_collection_changes_after_a_read : Specification
{
    EventStoreForTesting _store;
    DecisionRead<Lines> _read;
    bool _conflict;

    async Task Establish()
    {
        _store = new EventStoreForTesting(null, new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(LineAdded)],
            ModelBoundProjections = [typeof(Lines)]
        });
        (await _store.EventLog.Append("order", new LineAdded("one", "first"))).IsSuccess.ShouldBeTrue();
        (await _store.EventLog.Append("other-order", new LineAdded("one", "other"))).IsSuccess.ShouldBeTrue();
    }

    async Task Because()
    {
        _read = await _store.GetDecisionReads().GetDetached<Lines>("order");
        (await _store.EventLog.Append("order", new LineAdded("two", "second"))).IsSuccess.ShouldBeTrue();
        _conflict = (await _store.EventLog.AppendMany([], guardedBy: [_read])).ConcurrencyViolations.Any();
    }

    void Destroy() => _store.Dispose();

    [Fact] void should_return_only_the_children_of_the_source() => _read.Instance!.Items.Single().Name.ShouldEqual("first");
    [Fact] void should_refuse_an_append_after_the_collection_changed() => _conflict.ShouldBeTrue();

    [EventType]
    public record LineAdded(string LineId, string Name);

    public record Line(string Id, string Name);

    [Passive]
    public record Lines(string Id, [ChildrenFrom<LineAdded>(key: nameof(LineAdded.LineId), identifiedBy: nameof(Line.Id), parentKey: "$eventSourceId")] IEnumerable<Line> Items);
}
