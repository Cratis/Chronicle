// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_EventLogReadModels;

public class when_checking_whether_a_read_model_is_built_from_the_event_log : Specification
{
    IEventStoreStorage _eventStore;
    bool _fromTheEventLog;
    bool _fromAnInbox;
    bool _fromBoth;
    bool _withoutProducers;

    void Establish()
    {
        _eventStore = Substitute.For<IEventStoreStorage>();
        _eventStore.Projections.GetProducersFor("orders", null).Returns([Projection("orders-projection", EventSequenceId.Log)]);
        _eventStore.Projections.GetProducersFor("payments", null).Returns([Projection("payments-projection", $"{EventSequenceId.InboxPrefix}other-store")]);
        _eventStore.Projections.GetProducersFor("summaries", null).Returns([Projection("from-log", EventSequenceId.Log), Projection("from-system", EventSequenceId.System)]);
        _eventStore.Projections.GetProducersFor("orphans", null).Returns([]);
    }

    async Task Because()
    {
        _fromTheEventLog = await EventLogReadModels.IsBuiltFromEventLog(_eventStore, ReadModel("orders"));
        _fromAnInbox = await EventLogReadModels.IsBuiltFromEventLog(_eventStore, ReadModel("payments"));
        _fromBoth = await EventLogReadModels.IsBuiltFromEventLog(_eventStore, ReadModel("summaries"));
        _withoutProducers = await EventLogReadModels.IsBuiltFromEventLog(_eventStore, ReadModel("orphans"));
    }

    [Fact] void should_be_built_from_the_event_log_when_every_producer_observes_it() => _fromTheEventLog.ShouldBeTrue();
    [Fact] void should_not_be_built_from_the_event_log_when_produced_from_an_inbox() => _fromAnInbox.ShouldBeFalse();
    [Fact] void should_not_be_built_from_the_event_log_when_a_producer_observes_another_sequence() => _fromBoth.ShouldBeFalse();
    [Fact] void should_not_be_built_from_the_event_log_without_a_known_producer() => _withoutProducers.ShouldBeFalse();

    static ReadModelDefinition ReadModel(string identifier) => new(
        identifier,
        identifier,
        identifier,
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        $"{identifier}-projection",
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
        []);

    static ProjectionDefinition Projection(string identifier, EventSequenceId eventSequenceId) => new(
        ProjectionOwner.Client,
        eventSequenceId,
        identifier,
        "read-model",
        true,
        true,
        new(),
        new Dictionary<EventType, FromDefinition>(),
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        [],
        new(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>());
}
