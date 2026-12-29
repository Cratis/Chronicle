// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering;

public class with_a_read_model_stored_in_an_external_service : given.all_dependencies_with_configured_sink
{
    [ExternalServiceSink("CustomersApi", "PutCustomer", Remove = "DeleteCustomer", Read = "GetCustomer", Replay = ExternalServiceReplay.None)]
    class MyReadModel
    {
        public string Name { get; set; } = string.Empty;
    }

    Contracts.ReadModels.IReadModels _readModelsService;
    RegisterManyRequest _capturedRequest;
    IProjectionHandler _projectionHandler;

    void Establish()
    {
        _projectionHandler = Substitute.For<IProjectionHandler>();
        _projectionHandler.ReadModelType.Returns(typeof(MyReadModel));
        _projectionHandler.Id.Returns(new ProjectionId(Guid.NewGuid().ToString()));

        _projections.GetAllHandlers().Returns([_projectionHandler]);
        _reducers.GetAllHandlers().Returns([]);

        _readModelsService = Substitute.For<Contracts.ReadModels.IReadModels>();
        _services.ReadModels.Returns(_readModelsService);
        _readModelsService.When(_ => _.RegisterMany(Arg.Any<RegisterManyRequest>()))
            .Do(_ => _capturedRequest = _.Arg<RegisterManyRequest>());
    }

    async Task Because() => await _readModels.Register();

    [Fact] void should_register_with_the_external_service_sink() => _capturedRequest.ReadModels[0].Sink.TypeId.ShouldEqual(WellKnownSinkTypes.ExternalService.Value);
    [Fact] void should_name_the_service() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Service.ShouldEqual("CustomersApi");
    [Fact] void should_name_the_upsert() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Upsert.ShouldEqual("PutCustomer");
    [Fact] void should_name_the_remove() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Remove.ShouldEqual("DeleteCustomer");
    [Fact] void should_name_the_read() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Read.ShouldEqual("GetCustomer");
    [Fact] void should_carry_the_replay_setting() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Replay.ShouldEqual(Contracts.Sinks.ExternalServiceReplay.Disallowed);
}
