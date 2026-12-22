// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using context = Cratis.Chronicle.Integration.for_ReadModels.when_reading_a_hierarchy_for_a_decision.context;

namespace Cratis.Chronicle.Integration.for_ReadModels;

[Collection(ChronicleCollection.Name)]
public class when_reading_a_hierarchy_for_a_decision(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public bool AcceptedUnrelated;
        public bool AcceptedSameChildOnAnotherSource;
        public bool ConflictingRemoval;
        public Lines BeforeRemoval;
        public Lines AfterSameChildOnAnotherSource;
        public Pass AfterClear;

        public override IEnumerable<Type> EventTypes => [typeof(LineAdded), typeof(LineRemoved), typeof(NoteSet), typeof(NoteCleared), typeof(Unrelated)];
        public override IEnumerable<Type> ModelBoundProjections => [typeof(Lines), typeof(Pass)];

        async Task Because()
        {
            var source = Guid.NewGuid().ToString("D");
            var reader = EventStore.GetDecisionReads();
            (await EventStore.EventLog.Append(source, new LineAdded("one", "first"))).IsSuccess.ShouldBeTrue();
            var read = await reader.GetDetached<Lines>(source);
            BeforeRemoval = read.Instance!;

            (await EventStore.EventLog.Append(source, new Unrelated())).IsSuccess.ShouldBeTrue();
            AcceptedUnrelated = (await EventStore.EventLog.AppendMany([], guardedBy: [read])).IsSuccess;
            (await EventStore.EventLog.Append(Guid.NewGuid().ToString("D"), new LineAdded("one", "other"))).IsSuccess.ShouldBeTrue();
            AcceptedSameChildOnAnotherSource = (await EventStore.EventLog.AppendMany([], guardedBy: [read])).IsSuccess;
            AfterSameChildOnAnotherSource = (await reader.GetDetached<Lines>(source)).Instance!;
            (await EventStore.EventLog.Append(source, new LineRemoved("one"))).IsSuccess.ShouldBeTrue();
            ConflictingRemoval = (await EventStore.EventLog.AppendMany([], guardedBy: [read])).ConcurrencyViolations.Any();

            (await EventStore.EventLog.Append(source, new NoteSet("note"))).IsSuccess.ShouldBeTrue();
            (await reader.GetDetached<Pass>(source)).Instance!.Note!.Text.ShouldEqual("note");
            (await EventStore.EventLog.Append(source, new NoteCleared())).IsSuccess.ShouldBeTrue();
            AfterClear = (await reader.GetDetached<Pass>(source)).Instance!;
        }
    }

    [Fact] void should_return_the_child_that_was_added() => Context.BeforeRemoval.Items.Single().Name.ShouldEqual("first");
    [Fact] void should_not_conflict_with_an_unrelated_event() => Context.AcceptedUnrelated.ShouldBeTrue();
    [Fact] void should_not_conflict_with_the_same_child_on_another_source() => Context.AcceptedSameChildOnAnotherSource.ShouldBeTrue();
    [Fact] void should_not_read_the_same_child_from_another_source() => Context.AfterSameChildOnAnotherSource.Items.Single().Name.ShouldEqual("first");
    [Fact] void should_conflict_after_a_child_is_removed() => Context.ConflictingRemoval.ShouldBeTrue();
    [Fact] void should_return_null_after_a_nested_object_is_cleared() => Context.AfterClear.Note.ShouldBeNull();

    [EventType]
    public record LineAdded(string LineId, string Name);

    [EventType]
    public record LineRemoved(string LineId);

    [EventType]
    public record NoteSet(string Text);

    [EventType]
    public record NoteCleared;

    [EventType]
    public record Unrelated;

    public record Line(string Id, string Name);

    [Passive]
    public record Lines(
        Guid Id,
        [ChildrenFrom<LineAdded>(key: nameof(LineAdded.LineId), identifiedBy: nameof(Line.Id))]
        [RemovedWith<LineRemoved>(key: nameof(LineRemoved.LineId))] IEnumerable<Line> Items);

    [FromEvent<NoteSet>]
    [ClearWith<NoteCleared>]
    public record Note(string Text);

    [Passive]
    [FromEvent<NoteSet>]
    public record Pass(Guid Id, [Nested] Note? Note);
}
