// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.for_KeyResolvers;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating.given;

public class a_grandchild_waiting_for_a_usable_temporal_parent : a_keyed_projection_pipeline
{
    protected static readonly EventType _replyAdded = new("ReplyAdded", EventTypeGeneration.First);
    protected static readonly EventType _noteChanged = new("NoteChanged", EventTypeGeneration.First);
    static readonly DateOnly _rootId = new(2026, 12, 29);
    protected readonly List<ProjectionFuture> _pending = [];
    protected AppendedEvent _reply;
    AppendedEvent _unusableNote;

    protected IEnumerable<IDictionary<string, object?>> Notes => Children(_sink.Collection[_rootId], "notes");

    protected int ReplyWarnings => _pipelineLogger.Entries.Count(entry => entry.Level == LogLevel.Warning &&
        entry.State.Any(pair => pair.Key == "SequenceNumber" && Equals(pair.Value, _reply.Context.SequenceNumber.Value)));

    protected static IEnumerable<IDictionary<string, object?>> Children(IDictionary<string, object?> row, string property) =>
        row.TryGetValue(property, out var value) && value is IEnumerable children ? children.Cast<IDictionary<string, object?>>() : [];

    protected async Task HandleUsableNote()
    {
        var note = Event(_childUpdated, 33, "note", ("rootDate", _rootId));
        _eventSequenceStorage.WithParentHistory("note", _unusableNote, note);
        await _pipeline.Handle(note);
    }

    protected async Task HandleNoteChangedForReply()
    {
        var change = Event(_noteChanged, 33, "note", ("rootDate", _rootId), ("replyId", "reply"), ("text", "changed"));
        _eventSequenceStorage.WithParentHistory("note", _unusableNote, change);
        await _pipeline.Handle(change);
    }

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string","format":"date"},"lastValue":{"type":"string"},
              "notes":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"string"},
                "replies":{"type":"array","items":{"type":"object","properties":{
                  "id":{"type":"string"},"text":{"type":"string"},"count":{"type":"integer","format":"int64"}
                }}}
              }}}
            }}
            """);
        var replies = Child().WithFrom(_replyAdded, new(new Dictionary<PropertyPath, string> { ["count"] = "$count" }, "$eventSourceId", "noteId"))
            .WithFrom(_noteChanged, new(new Dictionary<PropertyPath, string> { ["text"] = "text" }, "replyId", "$eventSourceId"));
        var notes = Child().WithFrom(_childUpdated, new(new Dictionary<PropertyPath, string>(), "$eventSourceId", "rootDate"))
            .WithFrom(_noteChanged, new(new Dictionary<PropertyPath, string>(), "$eventSourceId", "rootDate")).WithChild("replies", replies);
        _definition = _definition.WithoutFrom().WithFrom(_valueChanged, new(new Dictionary<PropertyPath, string> { ["lastValue"] = "value" }, "rootDate", null))
            .WithChild("notes", notes) with
        {
            FromEvery = new(new Dictionary<PropertyPath, string>(), false)
        };
        await Start();
        _futures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>(_pending));
        _futures.AddFuture(Arg.Do<ProjectionFuture>(_pending.Add)).Returns(1);
        _futures.ResolveFuture(Arg.Do<ProjectionFutureId>(id => _pending.RemoveAll(future => future.Id == id))).Returns(Task.CompletedTask);
        var source = _rootId.ToString(CultureInfo.CurrentCulture);
        var root = Event(_valueChanged, 30, source, ("rootDate", _rootId), ("value", "created"));
        _eventSequenceStorage.WithParentHistory(source, root);
        _eventSequenceStorage.GetHeadSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>()).Returns(EventSequenceNumber.Unavailable);
        await _pipeline.Handle(root);
        _unusableNote = Event(_childUpdated, 31, "note", ("rootDate", "not-a-date"));
        _eventSequenceStorage.WithParentHistory("note", _unusableNote);
        _reply = Event(_replyAdded, 32, "reply", ("noteId", "note"));
    }
}
