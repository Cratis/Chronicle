// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Sinks;
using Grpc.Core;
using Definition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels;

public class when_the_external_service_is_not_registered : given.all_dependencies
{
    [Theory]
    [InlineData(nameof(IReadModels.RegisterMany))]
    [InlineData(nameof(IReadModels.RegisterSingle))]
    [InlineData(nameof(IReadModels.UpdateDefinition))]
    public async Task should_return_the_refusal_as_a_failed_precondition(string operation)
    {
        const string service = "UnknownService";
        var existing = _readModelDefinition with
        {
            Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: new(service, "Put", "Delete", "Get"))
        };
        var definition = existing.ToContract();
        var refusal = new ExternalServiceSinkRefused(definition.Type.Identifier, $"there is no external service named '{service}'.");
        var manager = Substitute.For<IReadModelsManager>();
        _grainFactory.GetGrain<IReadModelsManager>("application").Returns(manager);
        manager.GetDefinitions().Returns(Task.FromResult<IEnumerable<Definition>>([existing]));
        manager.Register(Arg.Any<IEnumerable<Definition>>()).Returns(Task.FromException(refusal));
        manager.RegisterSingle(Arg.Any<Definition>()).Returns(Task.FromException(refusal));
        manager.UpdateDefinition(Arg.Any<Definition>()).Returns(Task.FromException(refusal));

        var error = await Catch.Exception(() => operation switch
        {
            nameof(IReadModels.RegisterMany) => _service.RegisterMany(new() { EventStore = "application", ReadModels = [definition] }),
            nameof(IReadModels.RegisterSingle) => _service.RegisterSingle(new() { EventStore = "application", ReadModel = definition }),
            nameof(IReadModels.UpdateDefinition) => _service.UpdateDefinition(new() { EventStore = "application", ReadModel = definition }),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null)
        });

        error.ShouldBeOfExactType<RpcException>();
        var rpc = (RpcException)error;
        rpc.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
        rpc.Status.Detail.ShouldEqual(refusal.Message);
    }
}
