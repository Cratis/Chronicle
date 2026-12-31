// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Microsoft.Extensions.DependencyInjection;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_event_sequence_with_schedules : an_event_sequence
{
    protected static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    protected Storage.InMemory.ScheduledAppends.ScheduledAppendsStorage _schedules;
    protected Storage.InMemory.EventSequences.EventSequenceStorage _durableStorage;
    protected AppendManyResult _result;
    protected bool _eventTypeRegistered = true;
    protected IScheduledAppends _scheduler;
    protected IScheduledAppendsStorage _scheduleReads;

    protected EventToAppend AnEvent => new(EventSourceType.Default, _eventSourceId, EventStreamType.All, EventStreamId.Default, _eventType, [], new JsonObject());

    protected ScheduledAppendRequest Schedule(string key) => new(key, _due, AnEvent);

    /// <inheritdoc/>
    protected override async Task<EventSequence> CreateEventSequence()
    {
        _schedules = new();
        _durableStorage = new(EventStore, EventStoreNamespace, SequenceId, _identityStorage, null, _schedules);
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage, IAppendWithSchedulesStorage>();
        _namespaceStorage.GetEventSequence(Arg.Any<Concepts.EventSequences.EventSequenceId>()).Returns(_eventSequenceStorage);
        _eventTypesStorage.HasFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>()).Returns(_ => _eventTypeRegistered);
        ((IAppendWithSchedulesStorage)_eventSequenceStorage).AppendManyWithSchedules(Arg.Any<IEnumerable<EventToAppendToStorage>>(), Arg.Any<IReadOnlyList<ScheduledAppend>>())
            .Returns(call => _durableStorage.AppendManyWithSchedules(call.Arg<IEnumerable<EventToAppendToStorage>>(), call.Arg<IReadOnlyList<ScheduledAppend>>()));
        _scheduleReads = Substitute.For<IScheduledAppendsStorage>();
        _scheduleReads.Get(Arg.Any<string>(), Arg.Any<string>()).Returns(call => _schedules.Get(call.ArgAt<string>(0), call.ArgAt<string>(1)));
        _namespaceStorage.ScheduledAppends.Returns(_scheduleReads);
        _scheduler = Substitute.For<IScheduledAppends>();
        _silo.AddProbe(_ => _scheduler);
        _silo.AddService<IServiceProvider>(new ServiceCollection().AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web)).BuildServiceProvider());

        return await base.CreateEventSequence();
    }

    protected Task<AppendManyResult> AppendWithSchedules(params ScheduledAppendRequest[] schedules) =>
        _eventSequence.AppendManyWithSchedules([AnEvent], CorrelationId.New(), [], Identity.System, new(new Dictionary<EventSourceId, ConcurrencyScope>()), schedules);
}
