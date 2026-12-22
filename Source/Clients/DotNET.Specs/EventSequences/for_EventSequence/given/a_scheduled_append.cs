// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Identities;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class a_scheduled_append : all_dependencies
{
    protected EventSequence _eventSequence;
    protected IEventSources _eventSources;
    protected Contracts.Sequences.ScheduleAppendRequest _request;
    protected Contracts.Sequences.ScheduleAppendResponse _response;
    protected bool _capabilityAdvertised = true;
    protected bool _appendWithSchedulesAdvertised = true;
    protected Contracts.Sequences.AppendManyForEventSourcesRequest _appendRequest;
    protected Contracts.Sequences.AppendManyResponse _appendResponse;

    void Establish()
    {
        _connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IKernelCapabilities>();
        ((IChronicleServicesAccessor)_connection).Services.Returns(services);
        ((IKernelCapabilities)_connection).CapabilitiesAreKnown.Returns(true);
        ((IKernelCapabilities)_connection).Capabilities.Returns(_ => new[] { _capabilityAdvertised ? KernelCapabilities.ScheduledAppends : null, _appendWithSchedulesAdvertised ? KernelCapabilities.AppendWithSchedules : null }.OfType<string>().ToArray());
        _eventSources = Substitute.For<IEventSources>();
        _eventSources.GetFor(typeof(EventSources.for_EventSources.ShoppingCartEventSource)).Returns(new EventSourceDefinition(
            typeof(EventSources.for_EventSources.ShoppingCartEventSource),
            "ShoppingCart",
            string.Empty,
            ConcurrencyDimensions.EventSourceId,
            [
                new EventStream("Items", string.Empty, ConcurrencyDimensions.EventSourceId | ConcurrencyDimensions.EventStreamType | ConcurrencyDimensions.EventStreamId),
                new EventStream("Payment", string.Empty, ConcurrencyDimensions.None)
            ]));
        _eventSequence = new("store", "namespace", EventSequenceId.Log, _connection, _eventTypes, _constraints, _eventSerializer, _correlationIdAccessor, _concurrencyScopeStrategies, _causationManager, _unitOfWorkManager, _identityProvider, JsonSerializerOptions.Default, eventSources: _eventSources);
        _eventTypes.HasFor(typeof(string)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(string)).Returns(new EventType("trial-ended", EventTypeGeneration.First));
        _eventSerializer.Serialize(Arg.Any<string>()).Returns(new JsonObject());
        _identityProvider.GetCurrent().Returns(Identity.NotSet);
        _response = new() { Status = Contracts.ScheduledAppends.ScheduleAppendStatus.Scheduled, Revision = 3 };
        _sequences.ScheduleAppend(Arg.Any<Contracts.Sequences.ScheduleAppendRequest>(), CallContext.Default).Returns(call =>
        {
            _request = call.Arg<Contracts.Sequences.ScheduleAppendRequest>();
            return CommandResult<Contracts.Sequences.ScheduleAppendResponse>.Success(Guid.NewGuid(), _response);
        });
        _appendResponse = new() { SequenceNumbers = [1], Schedules = [new() { Status = Contracts.ScheduledAppends.ScheduleAppendStatus.Scheduled, Revision = 1 }] };
        _sequences.AppendManyForEventSources(Arg.Any<Contracts.Sequences.AppendManyForEventSourcesRequest>(), CallContext.Default).Returns(call =>
        {
            _appendRequest = call.Arg<Contracts.Sequences.AppendManyForEventSourcesRequest>();
            return CommandResult<Contracts.Sequences.AppendManyResponse>.Success(Guid.NewGuid(), _appendResponse);
        });
    }
}
