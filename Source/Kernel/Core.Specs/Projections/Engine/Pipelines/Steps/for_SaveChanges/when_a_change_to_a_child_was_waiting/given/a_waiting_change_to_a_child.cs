// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting.given;

/// <summary>
/// A stored document with children, and a change to the first child which another partition stored just after the event that
/// added the child had looked for waiting changes. The next event for the document is the one that finds it.
/// </summary>
public class a_waiting_change_to_a_child : for_SaveChanges.given.a_save_changes_step
{
    protected const string First = "first";
    protected const string Second = "second";
    protected InMemorySink _document;
    protected IProjectionFutures _futures;
    protected ProjectionFutureId _waiting;
    protected Changeset<AppendedEvent, ExpandoObject> _changes;
    protected SaveChanges _step;
    IDictionary<string, object?>[] _children;

    protected virtual string[] StoredChildren => [First];

    async Task Establish()
    {
        _waiting = ProjectionFutureId.New();
        _futures = Substitute.For<IProjectionFutures>();
        _document = new InMemorySink(_projection.ReadModel, new TypeFormats());
        var stored = ChangesetFrom(new ExpandoObject());
        foreach (var id in StoredChildren)
        {
            AddChild(stored, id);
        }

        await _document.ApplyChanges(_context.Key, stored, _context.EventSequenceNumber);

        _changes = ChangesetFrom((await _document.FindOrDefault(_context.Key))!);
        _context = _context with { Changeset = _changes };
        _step = new SaveChanges(_document, Substitute.For<IChangesetStorage>(), false, _logger, _futures);
    }

    protected static void AddChild(Changeset<AppendedEvent, ExpandoObject> changeset, string id) =>
        changeset.AddChild<ExpandoObject>("[children]", "id", id, [SetName("before")], IndexersFor(id));

    protected async Task Save()
    {
        // As when the waiting change is resolved: it starts from the state the event itself leads to.
        var waiting = ChangesetFrom(_changes.CurrentState);
        waiting.SetProperties([SetName("after")], IndexersFor(First));
        _context.AddPendingFutureSave(new Key(_context.Key.Value, IndexersFor(First)), waiting, _waiting);

        await _step.Perform(_projection, _context);

        IDictionary<string, object?> document = (await _document.FindOrDefault(_context.Key))!;
        _children = ((IEnumerable<object>)document["children"]!).Cast<IDictionary<string, object?>>().ToArray();
    }

    protected string? NameOf(string id) => _children.SingleOrDefault(child => Equals(child["id"], id))?["name"]?.ToString();

    static ArrayIndexers IndexersFor(string id) => new([new ArrayIndexer("[children]", "id", id)]);

    static PropertyMapper<AppendedEvent, ExpandoObject> SetName(string name) => (_, state, indexers) =>
    {
        PropertyPath path = "[children].name";
        var original = path.GetValue(state, indexers);
        path.SetValue(state, name, indexers);
        return new PropertyDifference(path, original, name, indexers);
    };

    Changeset<AppendedEvent, ExpandoObject> ChangesetFrom(ExpandoObject state) => new(new ObjectComparer(), _context.Event, state);
}
