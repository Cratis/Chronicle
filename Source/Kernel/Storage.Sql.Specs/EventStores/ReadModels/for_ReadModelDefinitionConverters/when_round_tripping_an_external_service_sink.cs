// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionConverters;

public class when_round_tripping_an_external_service_sink : Specification
{
    Concepts.ReadModels.ReadModelDefinition _result;
    Concepts.ReadModels.ReadModelDefinition _plain;
    ReadModelDefinition _stored;

    void Because()
    {
        var schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() };
        var external = new Concepts.ReadModels.ReadModelDefinition(
            "customer",
            "customers",
            "Customer",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "customer-projection",
            new SinkDefinition(Guid.Empty, WellKnownSinkTypes.ExternalService, null, new ExternalServiceSinkConfiguration(new ExternalServiceName("CustomersApi"), "Put", "Delete", "Get", ExternalServiceReplay.None, [new(new ExternalServiceName("MailboxApi"), "PutMailbox", "DeleteMailbox", "GetMailbox")])),
            schemas,
            []);
        var plain = external with { Sink = new SinkDefinition(Guid.Empty, WellKnownSinkTypes.MongoDB) };

        _stored = external.ToSql();
        _result = _stored.ToKernel();
        _plain = plain.ToSql().ToKernel();
    }

    [Fact] void should_store_the_sink_type() => _stored.SinkType.ShouldEqual(WellKnownSinkTypes.ExternalService.Value);
    [Fact] void should_keep_the_external_service_target() => _result.Sink.ExternalService.ShouldNotBeNull();
    [Fact] void should_keep_the_service() => _result.Sink.ExternalService!.Service.Value.ShouldEqual("CustomersApi");
    [Fact] void should_keep_the_operations() => (_result.Sink.ExternalService!.Upsert, _result.Sink.ExternalService.Remove, _result.Sink.ExternalService.Read).ShouldEqual(("Put", "Delete", "Get"));
    [Fact] void should_keep_the_replay_setting() => _result.Sink.ExternalService!.Replay.ShouldEqual(ExternalServiceReplay.None);
    [Fact] void should_keep_the_further_services() => _result.Sink.ExternalService!.Then!.Single().Service.Value.ShouldEqual("MailboxApi");
    [Fact] void should_not_invent_a_target_for_other_sinks() => _plain.Sink.ExternalService.ShouldBeNull();
}
