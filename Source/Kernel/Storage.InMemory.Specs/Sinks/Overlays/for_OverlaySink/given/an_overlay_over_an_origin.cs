// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.given;

/// <summary>
/// Main has two orders, <c language="text">a</c> joined to customer <c language="text">first</c> and
/// <c language="text">b</c> joined to customer <c language="text">second</c>, both holding the line
/// <c language="text">line-1</c>. The rehearsal Staging has nothing of its own yet.
/// </summary>
public class an_overlay_over_an_origin : Specification
{
    protected const ulong SeededAt = 10UL;
    protected const ulong WrittenAt = 3UL;
    protected static readonly ReadModelContainerName _container = "orders";
    protected InMemorySink _origin;
    protected InMemorySink _own;
    protected BranchTombstoneStorage _tombstoneStorage;
    protected OverlayTombstones _tombstones;
    protected OverlaySink _overlay;

    async Task Establish()
    {
        _origin = new InMemorySink(ReadModel(), new TypeFormats());
        _own = new InMemorySink(ReadModel(), new TypeFormats());
        _tombstoneStorage = new();
        _tombstones = new(_tombstoneStorage, BranchSuffix.For(new RehearsalName("Staging")), _container);
        _overlay = new(_own, _origin, _tombstones);
        await Seed("a", "first");
        await Seed("b", "second");
    }

    protected static Key KeyFor(string row) => new(row, ArrayIndexers.NoIndexers);

    protected static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject? initial, params Change[] changes)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initial ?? new ExpandoObject());
        changeset.Changes.Returns(changes);
        changeset.HasBeenRemoved().Returns(changes.OfType<Removed>().Any());
        return changeset;
    }

    protected static PropertiesChanged<ExpandoObject> Set(ExpandoObject? initial, string property, object? value) =>
        new(initial ?? new ExpandoObject(), [new PropertyDifference(new PropertyPath(property), null, value)]);

    protected static IDictionary<string, object?>? Row(InMemorySink sink, string row) =>
        sink.Collection.TryGetValue(row, out var instance) ? instance : null;

    protected static IDictionary<string, object?>[] Lines(IDictionary<string, object?> row) =>
        ((IEnumerable<object>)row["lines"]!).Cast<IDictionary<string, object?>>().ToArray();

    protected async Task<ExpandoObject?> ReadForWrite(string row) => (await _overlay.FindOrDefault(KeyFor(row)))?.Clone();

    void Destroy()
    {
        _origin.Dispose();
        _own.Dispose();
    }

    static ReadModelDefinition ReadModel() => new(
        "orders",
        "orders",
        "orders",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
        []);

    async Task Seed(string row, string customer)
    {
        var line = new ExpandoObject();
        var lineFields = (IDictionary<string, object?>)line;
        lineFields["lineId"] = "line-1";
        lineFields["product"] = "socks";
        var seed = new ExpandoObject();
        var fields = (IDictionary<string, object?>)seed;
        fields["customerId"] = customer;
        fields["customerName"] = $"{customer} customer";
        fields["status"] = "placed";
        fields["lines"] = new List<object> { line };
        await _origin.ApplyChanges(KeyFor(row), Changeset(seed), SeededAt);
    }
}
