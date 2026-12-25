// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_a_from_event_sets_the_join_property.given;

/// <summary>
/// An order projection that joins the registration of its customer, running the real factory, pipeline steps, event log
/// and sink in memory (Cratis/Chronicle#7050).
/// </summary>
public class an_order_joined_to_its_customer : for_ProjectionFactory.when_creating.given.a_child_collection_projection
{
    protected const string OrderId = "order";
    protected const string FirstCustomer = "c1";
    protected const string SecondCustomer = "c2";

    protected static readonly EventType _customerRegistered = new("CustomerRegistered", EventTypeGeneration.First);
    protected static readonly EventType _customerRenamed = new("CustomerRenamed", EventTypeGeneration.First);
    static readonly EventType _orderPlaced = new("OrderPlaced", EventTypeGeneration.First);
    static readonly EventType _orderChanged = new("OrderChanged", EventTypeGeneration.First);

    EventSequenceStorage _eventLog;
    InMemorySink _sink;
    IProjection _projection;
    ProjectionPipeline _pipeline;
    ulong _nextSequenceNumber;

    protected virtual PropertyPath JoinProperty => "customerId";

    protected virtual PropertyExpression OrderKey => WellKnownExpressions.EventSourceId;

    protected virtual IReadOnlyDictionary<PropertyPath, string> JoinedProperties => new Dictionary<PropertyPath, string>
    {
        ["customerName"] = "name",
        ["registrations"] = WellKnownExpressions.Count
    };

    protected virtual IReadOnlyDictionary<PropertyPath, string> OrderProperties => new Dictionary<PropertyPath, string> { [JoinProperty] = "customerId" };

    protected virtual IReadOnlyDictionary<EventType, JoinDefinition> Joins => new Dictionary<EventType, JoinDefinition>
    {
        [_customerRegistered] = new(JoinProperty, JoinedProperties, PropertyExpression.NotSet)
    };

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string"},
              "customerId":{"type":"string"},
              "customerName":{"type":"string"},
              "registrations":{"type":"integer","format":"int32"}
            }}
            """);
        var setsJoinProperty = new FromDefinition(OrderProperties, OrderKey, null);
        _definition = _definition with
        {
            From = new Dictionary<EventType, FromDefinition> { [_orderPlaced] = setsJoinProperty, [_orderChanged] = setsJoinProperty },
            Join = Joins,
            Children = new Dictionary<PropertyPath, ChildrenDefinition>()
        };

        _eventLog = new EventSequenceStorage(_eventStore, _namespace, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        _eventSequenceStorage
            .TryGetLastEventBefore(Arg.Any<EventTypeId>(), Arg.Any<EventSourceId>(), Arg.Any<EventSequenceNumber>())
            .Returns(call => _eventLog.TryGetLastEventBefore(call.ArgAt<EventTypeId>(0), call.ArgAt<EventSourceId>(1), call.ArgAt<EventSequenceNumber>(2)));

        var formats = new TypeFormats();
        _sink = new InMemorySink(_readModel, formats);
        _projection = await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        _pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            Substitute.For<IChangesetStorage>(),
            new ObjectComparer(),
            [
                new ResolveKey(_eventLog, _sink, formats, NullLogger<ResolveKey>.Instance),
                new SetInitialState(_sink, NullLogger<SetInitialState>.Instance),
                new HandleEvent(_eventLog, _sink, NullLogger<HandleEvent>.Instance),
                new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance)
            ],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask);
    }

    void Destroy()
    {
        (_projection as IDisposable)?.Dispose();
        _sink.Dispose();
    }

    protected Task CustomerRegistered(string customer, string name) => Project(customer, _customerRegistered, new { name });

    protected Task CustomerRenamed(string customer, string name) => Project(customer, _customerRenamed, new { name });

    protected Task OrderPlaced(string customer) => Project(OrderId, _orderPlaced, new { customerId = customer });

    protected Task OrderChanged(string customer) => Project(OrderId, _orderChanged, new { customerId = customer });

    protected IDictionary<string, object?> StoredOrder(string key = OrderId) => _sink.Collection[key];

    async Task Project(EventSourceId eventSourceId, EventType eventType, object content)
    {
        var sequenceNumber = _nextSequenceNumber++;
        await _eventLog.Append(
            sequenceNumber,
            EventSourceType.Default,
            eventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            eventType,
            CorrelationId.New(),
            [],
            [],
            [],
            DateTimeOffset.UnixEpoch.AddSeconds(sequenceNumber),
            new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = content.AsExpandoObject() },
            new Dictionary<EventTypeGeneration, EventHash>());
        await _pipeline.Handle(_eventLog.Events.Single(_ => _.Context.SequenceNumber == sequenceNumber));
    }
}
