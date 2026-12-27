// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting.given;

/// <summary>
/// A document with children, and a change to one of them which another partition stored just after the event that added
/// that child had looked for waiting changes. The next event for the document is the one that finds it.
/// </summary>
public class a_waiting_change_to_a_child : all_dependencies
{
    protected const string First = "first";
    protected const string Second = "second";
    protected ProjectionFutureId _waiting;
    protected Changeset<AppendedEvent, ExpandoObject> _changes;
    protected ExpandoObject _document;
    protected SaveChanges _step;
    protected ProjectionEventContext _result;
    protected AppendedEvent _waitingEvent;
    InMemorySink _documents;

    protected virtual ExpandoObject Stored => With(new ExpandoObject(), "children", Child(First));

    void Establish()
    {
        _waiting = ProjectionFutureId.New();
        _documents = new InMemorySink(_projection.ReadModel, new TypeFormats());
        _waitingEvent = _context.Event with { Context = _context.Event.Context with { EventSourceId = "waiting-source" } };
        _changes = ChangesetFrom(_context.Event, Stored);
        _context = _context with { Changeset = _changes };
        _step = new SaveChanges(_documents, _changesetStorage, false, _logger, _futures);
    }

    protected static ExpandoObject Child(string id)
    {
        var child = new ExpandoObject();
        IDictionary<string, object?> values = child;
        values["id"] = id;
        values["name"] = "before";
        return child;
    }

    protected static ExpandoObject With(ExpandoObject target, string collection, params object[] children)
    {
        IDictionary<string, object?> values = target;
        values[collection] = children.ToList();
        return target;
    }

    protected static string? NameOf(ExpandoObject parent, string id)
    {
        IDictionary<string, object?>? child = ChildOf(parent, "children", id);
        return child?["name"]?.ToString();
    }

    protected static ExpandoObject? ChildOf(ExpandoObject parent, string collection, string id)
    {
        IDictionary<string, object?> values = parent;
        return ((IEnumerable<object>)values[collection]!)
            .Cast<ExpandoObject>()
            .SingleOrDefault(child => Equals(((IDictionary<string, object?>)child)["id"], id));
    }

    protected static ArrayIndexers IndexersFor(string id) => new([new ArrayIndexer("[children]", "id", id)]);

    protected static PropertyMapper<AppendedEvent, ExpandoObject> SetName(string path, string name) => (_, state, indexers) =>
    {
        var property = new PropertyPath(path);
        var original = property.GetValue(state, indexers);
        property.SetValue(state, name, indexers);
        return new PropertyDifference(property, original, name, indexers);
    };

    protected async Task Save(string path, ArrayIndexers waitingFor)
    {
        // As when the waiting change is resolved: it starts from the state the event itself leads to.
        var waiting = ChangesetFrom(_waitingEvent, _changes.CurrentState);
        waiting.SetProperties([SetName(path, "after")], waitingFor);
        _context.AddPendingFutureSave(new Key(_context.Key.Value, waitingFor), waiting, _waiting);

        _result = await _step.Perform(_projection, _context);
        _document = (await _documents.FindOrDefault(_context.Key))!;
    }

    Changeset<AppendedEvent, ExpandoObject> ChangesetFrom(AppendedEvent @event, ExpandoObject state) => new(new ObjectComparer(), @event, state);
}
