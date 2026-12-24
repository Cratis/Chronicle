// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_SinkFactory.when_replaying_a_named_sink;

public class and_the_kernel_stores_events_in_mongodb : given.a_named_sql_sink_on_a_mongodb_kernel
{
    const string Backup = "orders-20260607110000-11111111";

    ISink _sink;
    Key _key;
    ReplayContext _context;
    int _promoted;
    int _afterRedelivery;
    int _afterMissedEvent;
    int _inBackup;

    async Task Establish()
    {
        _key = new Key("order-1", ArrayIndexers.NoIndexers);
        _context = new(new ReadModelType("orders", ReadModelGeneration.First), "orders", Backup, DateTimeOffset.UtcNow);
        _sink = await _sinks.GetFor(_readModel);
        await SetTotal(5, "customer-1", 10);
        await SetTotal(6, "customer-2", 11);
    }

    async Task Because()
    {
        await _sink.BeginReplay(_context);
        await SetTotal(1, "customer-1", 10);
        await _sink.EndReplay(_context);
        _promoted = await LiveTotal();
        await SetTotal(9, "customer-1", 10);
        _afterRedelivery = await LiveTotal();
        await SetTotal(2, "customer-2", 11);
        _afterMissedEvent = await LiveTotal();
        _inBackup = TotalOf((await _sink.GetInstances(Backup, 0, 10, ReadModelInstanceVisibility.IncludeUninitialized)).Instances.Single());
    }

    [Fact] void should_promote_the_replayed_read_model() => _promoted.ShouldEqual(1);
    [Fact] void should_skip_an_event_the_replay_applied() => _afterRedelivery.ShouldEqual(1);
    [Fact] void should_apply_an_event_only_the_replaced_table_had_applied() => _afterMissedEvent.ShouldEqual(2);
    [Fact] void should_keep_the_previous_read_model_as_a_backup() => _inBackup.ShouldEqual(6);

    static int TotalOf(IDictionary<string, object?> instance) => Convert.ToInt32(instance["total"], CultureInfo.InvariantCulture);

    async Task<int> LiveTotal() => TotalOf((await _sink.FindInPrimaryOrDefault(_key))!);

    async Task SetTotal(int total, string partition, ulong sequenceNumber)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["total"] = total;
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Incoming.Returns(new AppendedEvent(EventContext.Empty with { EventSourceId = partition, SequenceNumber = sequenceNumber }, new ExpandoObject()));
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.CurrentState.Returns(state);
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(state, [new PropertyDifference(new PropertyPath("total"), null, total)])]);
        await _sink.ApplyChanges(_key, changeset, sequenceNumber, SinkWriteMode.ExactlyOnce);
    }
}
