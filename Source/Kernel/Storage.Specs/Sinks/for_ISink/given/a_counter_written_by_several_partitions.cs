// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.given;

/// <summary>
/// One counter document that events of several partitions increment, written exactly once through whichever sink the harness supplies.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class a_counter_written_by_several_partitions<THarness> : an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    /// <summary>
    /// Reads the counter, adds one to it and writes it back exactly once, the way a pipeline attempt does.
    /// </summary>
    /// <param name="partition">The event source id of the event.</param>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Awaitable task.</returns>
    protected Task Increment(string partition, ulong sequenceNumber) => Increment(_sink, partition, sequenceNumber);

    /// <summary>
    /// Reads the counter through a given sink, adds one to it and writes it back exactly once.
    /// </summary>
    /// <param name="sink">The sink to write through.</param>
    /// <param name="partition">The event source id of the event.</param>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task Increment(ISink sink, string partition, ulong sequenceNumber)
    {
        var initial = await sink.FindOrDefault(_key) ?? new ExpandoObject();
        await sink.ApplyChanges(_key, CountOneMore(initial, partition, sequenceNumber), sequenceNumber, SinkWriteMode.ExactlyOnce);
    }

    /// <summary>
    /// Reads the counter back, or zero when the read model is not there.
    /// </summary>
    /// <returns>The stored count.</returns>
    protected Task<int> StoredCount() => StoredCount(_sink);

    /// <summary>
    /// Reads the counter back through a given sink, or zero when the read model is not there.
    /// </summary>
    /// <param name="sink">The sink to read through.</param>
    /// <returns>The stored count.</returns>
    protected async Task<int> StoredCount(ISink sink) => await CurrentCountOrNull(sink) ?? 0;

    /// <summary>
    /// Reads the counter back from the live documents, also when the sink is still replaying, or zero when the read model is not there.
    /// </summary>
    /// <returns>The live count.</returns>
    protected async Task<int> LiveCount()
    {
        IDictionary<string, object?>? instance = await _sink.FindInPrimaryOrDefault(_key);
        return instance is null ? 0 : Convert.ToInt32(instance["count"], CultureInfo.InvariantCulture);
    }

    static IChangeset<AppendedEvent, ExpandoObject> CountOneMore(ExpandoObject initial, string partition, ulong sequenceNumber)
    {
        var values = (IDictionary<string, object?>)initial;
        var previous = values.TryGetValue("count", out var existing) && existing is not null
            ? Convert.ToInt32(existing, CultureInfo.InvariantCulture)
            : 0;
        var count = previous + 1;

        var state = new ExpandoObject();
        foreach (var (name, value) in values)
        {
            ((IDictionary<string, object?>)state)[name] = value;
        }

        ((IDictionary<string, object?>)state)["count"] = count;

        PropertyDifference[] differences = [new PropertyDifference(new PropertyPath("count"), previous, count)];
        var propertiesChanged = new PropertiesChanged<ExpandoObject>(state, differences);

        var incoming = new AppendedEvent(EventContext.Empty with { EventSourceId = partition, SequenceNumber = sequenceNumber }, new ExpandoObject());
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Incoming.Returns(incoming);
        changeset.InitialState.Returns(initial);
        changeset.CurrentState.Returns(state);
        Change[] changes = [propertiesChanged];
        changeset.Changes.Returns(changes);
        changeset.HasBeenRemoved().Returns(false);
        changeset.HasJoined().Returns(false);
        return changeset;
    }
}
