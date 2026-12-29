// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering;

public class with_a_read_model_stored_in_several_external_services : given.all_dependencies_with_configured_sink
{
    [ExternalServiceSink("DirectoryApi", "PutUser", Remove = "DeleteUser", Read = "GetUser")]
    [ExternalServiceSinkThen(2, "GroupsApi", "PutMembership", Remove = "DeleteMembership", Read = "GetMembership")]
    [ExternalServiceSinkThen(1, "MailboxApi", "PutMailbox", Remove = "DeleteMailbox", Read = "GetMailbox")]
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

    [Fact] void should_write_the_first_service_first() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Service.ShouldEqual("DirectoryApi");
    [Fact] void should_declare_the_further_services_in_order() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Then.Select(_ => _.Service).ShouldEqual(["MailboxApi", "GroupsApi"]);
    [Fact] void should_carry_the_operations_of_a_further_service() => _capturedRequest.ReadModels[0].Sink.ExternalService!.Then[0].Remove.ShouldEqual("DeleteMailbox");
}
