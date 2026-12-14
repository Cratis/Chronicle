// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Identities;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class a_scheduled_append : all_dependencies
{
    protected EventSequence _eventSequence;
    protected Contracts.Sequences.ScheduleAppendRequest _request;
    protected Contracts.Sequences.ScheduleAppendResponse _response;
    protected bool _capabilityAdvertised = true;

    void Establish()
    {
        _connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IKernelCapabilities>();
        ((IChronicleServicesAccessor)_connection).Services.Returns(services);
        ((IKernelCapabilities)_connection).CapabilitiesAreKnown.Returns(true);
        ((IKernelCapabilities)_connection).Capabilities.Returns(_ => _capabilityAdvertised ? [KernelCapabilities.ScheduledAppends] : []);
        _eventSequence = new("store", "namespace", EventSequenceId.Log, _connection, _eventTypes, _constraints, _eventSerializer, _correlationIdAccessor, _concurrencyScopeStrategies, _causationManager, _unitOfWorkManager, _identityProvider, JsonSerializerOptions.Default);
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
    }
}
