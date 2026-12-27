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
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline.when_projecting_an_event_fails.given;

/// <summary>
/// An order projection that adds up amounts and joins the registration of its customer, running the real factory,
/// pipeline steps, event log and sink in memory.
/// </summary>
public class two_orders_with_a_total : for_ProjectionFactory.when_creating.given.a_child_collection_projection
{
    protected const string FirstOrder = "first-order";
    protected const string SecondOrder = "second-order";
    protected const string Customer = "customer";

    static readonly EventType _customerRegistered = new("CustomerRegistered", EventTypeGeneration.First);
    static readonly EventType _orderPlaced = new("OrderPlaced", EventTypeGeneration.First);

    /// <summary>The failure of the next lookup of a joined event; <see langword="null"/> when the lookup works.</summary>
    protected Exception? _lookupFailure;

    /// <summary>The exception thrown while the next joined event is read; <see langword="null"/> when it can be read.</summary>
    protected Exception? _readFailure;

    EventSequenceStorage _eventLog;
    InMemorySink _sink;
    IProjection _projection;
    ProjectionPipeline _pipeline;
    ulong _nextSequenceNumber;

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string"},
              "customerId":{"type":"string"},
              "customerName":{"type":"string"},
              "total":{"type":"number","format":"decimal"}
            }}
            """);
        _definition = _definition with
        {
            From = new Dictionary<EventType, FromDefinition>
            {
                [_orderPlaced] = new(
                    new Dictionary<PropertyPath, string>
                    {
                        ["customerId"] = "customerId",
                        ["total"] = $"{WellKnownExpressions.Add}(amount)"
                    },
                    WellKnownExpressions.EventSourceId,
                    null)
            },
            Join = new Dictionary<EventType, JoinDefinition>
            {
                [_customerRegistered] = new("customerId", new Dictionary<PropertyPath, string> { ["customerName"] = "name" }, PropertyExpression.NotSet)
            },
            Children = new Dictionary<PropertyPath, ChildrenDefinition>()
        };

        _eventLog = new EventSequenceStorage(_eventStore, _namespace, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        _eventSequenceStorage
            .TryGetLastEventBefore(Arg.Any<EventTypeId>(), Arg.Any<EventSourceId>(), Arg.Any<EventSequenceNumber>())
            .Returns(call => (_readFailure, _lookupFailure) switch
            {
                ({ } failure, _) => Task.FromException<Catch<Option<AppendedEvent>>>(failure),
                (_, { } failure) => Task.FromResult(Catch<Option<AppendedEvent>>.Failed(failure)),
                _ => _eventLog.TryGetLastEventBefore(call.ArgAt<EventTypeId>(0), call.ArgAt<EventSourceId>(1), call.ArgAt<EventSequenceNumber>(2))
            });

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

        await Handle(await Append(Customer, _customerRegistered, new { name = "Ada" }));
    }

    void Destroy()
    {
        (_projection as IDisposable)?.Dispose();
        _sink.Dispose();
    }

    protected Task<AppendedEvent> OrderPlaced(string order, decimal? amount) => Append(order, _orderPlaced, new { customerId = Customer, amount });

    protected Task Handle(AppendedEvent @event) => _pipeline.Handle(@event);

    protected object? Stored(string order, string property) =>
        _sink.Collection.TryGetValue(order, out var state) && ((IDictionary<string, object?>)state).TryGetValue(property, out var value) ? value : null;

    async Task<AppendedEvent> Append(EventSourceId eventSourceId, EventType eventType, object content)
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
        return _eventLog.Events.Single(_ => _.Context.SequenceNumber == sequenceNumber);
    }
}
