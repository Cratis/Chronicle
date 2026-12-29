// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;
using ProtoBuf;

namespace Cratis.Chronicle.Services.Sinks.for_SinkDefinitionConverters.when_round_tripping;

public class and_the_target_is_an_external_service : Specification
{
    SinkDefinition _definition;
    SinkDefinition _result;
    SinkDefinition _withoutOptionalOperations;
    Contracts.Sinks.SinkDefinition _wire;

    void Establish() => _definition = new(new(Guid.NewGuid()), WellKnownSinkTypes.ExternalService, null, new ExternalServiceSinkConfiguration(new ExternalServiceName("CustomersApi"), "Put", "Delete", "Get", ExternalServiceReplay.None, [new(new ExternalServiceName("MailboxApi"), "PutMailbox", "DeleteMailbox", "GetMailbox")]));

    void Because()
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, _definition.ToContract());
        stream.Position = 0;
        _wire = Serializer.Deserialize<Contracts.Sinks.SinkDefinition>(stream);
        _result = _wire.ToChronicle();
        _withoutOptionalOperations = new SinkDefinition(new(Guid.NewGuid()), WellKnownSinkTypes.ExternalService, null, new ExternalServiceSinkConfiguration(new ExternalServiceName("CustomersApi"), "Put")).ToContract().ToChronicle();
    }

    [Fact] void should_use_the_external_service_sink_type() => _wire.TypeId.ShouldEqual(WellKnownSinkTypes.ExternalService.Value);
    [Fact] void should_preserve_the_service() => _result.ExternalService!.Service.Value.ShouldEqual("CustomersApi");
    [Fact] void should_preserve_the_operations() => (_result.ExternalService!.Upsert, _result.ExternalService.Remove, _result.ExternalService.Read).ShouldEqual(("Put", "Delete", "Get"));
    [Fact] void should_preserve_the_replay_setting() => _result.ExternalService!.Replay.ShouldEqual(ExternalServiceReplay.None);
    [Fact] void should_preserve_the_further_services() => _result.ExternalService!.Targets.Select(_ => _.Service.Value).ShouldEqual(["CustomersApi", "MailboxApi"]);
    [Fact] void should_preserve_the_operations_of_a_further_service() => _result.ExternalService!.Then![0].Remove.ShouldEqual("DeleteMailbox");
    [Fact] void should_have_no_event_sequence_target() => _result.EventSequence.ShouldBeNull();
    [Fact] void should_keep_optional_operations_absent() => (_withoutOptionalOperations.ExternalService!.Remove, _withoutOptionalOperations.ExternalService.Read).ShouldEqual((null, null));
}
