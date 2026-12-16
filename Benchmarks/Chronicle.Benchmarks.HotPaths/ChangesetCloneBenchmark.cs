// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Benchmarks.HotPaths;

/// <summary>
/// Measures changeset operations on documents of varying sizes without event loading, the projection pipeline, or sinks.
/// Run with --anyCategories ChangesetClone --memory --job short --inProcess.
/// </summary>
[MemoryDiagnoser]
[BenchmarkCategory("ChangesetClone")]
public class ChangesetCloneBenchmark
{
    const int FoldEvents = 20;
    const string Revision = "revision";
    const string AccountId = "accountId";
    const string Children = "children";
    const string AccountKey = "account-1";

    static readonly PropertyPath _joinPath = AccountId;
    static readonly PropertyPath _childrenPath = Children;
    static readonly PropertyMapper<AppendedEvent, ExpandoObject>[] _mappers =
    [
        PropertyMappers.FromEventValueProvider(Revision, @event => ((IDictionary<string, object?>)@event.Content)[Revision]!)
    ];

    readonly ObjectComparer _comparer = new();
    ExpandoObject _initialState = null!;
    ExpandoObject _newChild = null!;
    AppendedEvent _unchanged = null!;
    AppendedEvent[] _events = null!;

    /// <summary>
    /// Gets or sets the number of children in the starting document.
    /// </summary>
    [Params(10, 100, 1000)]
    public int ChildCount { get; set; }

    /// <summary>
    /// Builds the starting document, new child, and event payloads outside measurement.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        _initialState = WithRevision(0);
        var document = (IDictionary<string, object?>)_initialState;
        document[AccountId] = AccountKey;
        document[Children] = Enumerable.Range(0, ChildCount).Select(index => (object)CreateChild(index)).ToList();
        _newChild = CreateChild(ChildCount);
        _unchanged = new(EventContext.Empty, WithRevision(0));
        _events = Enumerable.Range(1, FoldEvents).Select(revision => new AppendedEvent(EventContext.Empty, WithRevision(revision))).ToArray();
    }

    /// <summary>
    /// Sets a root property to a new value and records the difference.
    /// </summary>
    /// <returns>The resulting state.</returns>
    [Benchmark]
    public ExpandoObject SetPropertiesChanged() => ApplyRevision(_initialState, _events[0]);

    /// <summary>
    /// Sets the same property to its existing value, producing no difference.
    /// </summary>
    /// <returns>The unchanged state.</returns>
    [Benchmark]
    public ExpandoObject SetPropertiesUnchanged() => ApplyRevision(_initialState, _unchanged);

    /// <summary>
    /// Creates a join changeset without applying any downstream mappings.
    /// </summary>
    /// <returns>The join changeset.</returns>
    [Benchmark]
    public IChangeset<AppendedEvent, ExpandoObject> Join() =>
        new Changeset<AppendedEvent, ExpandoObject>(_comparer, _events[0], _initialState).Join(_joinPath, AccountKey, ArrayIndexers.NoIndexers);

    /// <summary>
    /// Creates a resolved join changeset using an already available event.
    /// </summary>
    /// <returns>The resolved join changeset.</returns>
    [Benchmark]
    public IChangeset<AppendedEvent, ExpandoObject> ResolvedJoin() =>
        new Changeset<AppendedEvent, ExpandoObject>(_comparer, _events[0], _initialState).ResolvedJoin(_joinPath, AccountKey, _events[1], ArrayIndexers.NoIndexers);

    /// <summary>
    /// Appends an already mapped child to the document's collection.
    /// </summary>
    /// <returns>The resulting state.</returns>
    [Benchmark]
    public ExpandoObject AddChild()
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(_comparer, _events[0], _initialState);
        changeset.AddChild(_childrenPath, _newChild);
        return changeset.CurrentState;
    }

    /// <summary>
    /// Folds 20 property-setting events with a fresh changeset per event, passing each resulting state to the next.
    /// BenchmarkDotNet reports the cost per event.
    /// </summary>
    /// <returns>The final state.</returns>
    [Benchmark(OperationsPerInvoke = FoldEvents)]
    public ExpandoObject Fold()
    {
        var state = _initialState;
        foreach (var @event in _events)
        {
            state = ApplyRevision(state, @event);
        }

        return state;
    }

    /// <summary>
    /// Measures the matching chain of deep clones without event mappings or changeset bookkeeping.
    /// Comparing the per-event cost with <see cref="Fold"/> estimates its clone share, not elapsed time saved by an optimization.
    /// </summary>
    /// <returns>The final clone.</returns>
    [Benchmark(OperationsPerInvoke = FoldEvents)]
    public ExpandoObject FoldCloneOnly()
    {
        var state = _initialState;
        for (var index = 0; index < FoldEvents; index++)
        {
            state = state.Clone();
        }

        return state;
    }

    static ExpandoObject WithRevision(int revision)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[Revision] = revision;
        return state;
    }

    static ExpandoObject CreateChild(int index)
    {
        var child = new ExpandoObject();
        var details = new ExpandoObject();
        var properties = (IDictionary<string, object?>)child;
        properties["id"] = index;
        properties["details"] = details;
        var detailProperties = (IDictionary<string, object?>)details;
        detailProperties["name"] = $"item-{index}";
        detailProperties["active"] = true;
        return child;
    }

    ExpandoObject ApplyRevision(ExpandoObject state, AppendedEvent @event)
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(_comparer, @event, state);
        changeset.SetProperties(_mappers, ArrayIndexers.NoIndexers);
        return changeset.CurrentState;
    }
}
