// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Sinks;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;
using Definition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Server.for_KernelHostComposition;

public class when_registering_a_read_model_over_grpc_for_an_unknown_external_service : given.an_authenticated_kernel_pipeline
{
    const string ServiceName = "UnknownService";
    readonly ExternalServiceSinkRefused _refusal = new("customers", $"there is no external service named '{ServiceName}'.");
    RpcException _error;

    protected override void ConfigureServices(IServiceCollection services)
    {
        var manager = Substitute.For<IReadModelsManager>();
        _issuer.GrainFactory.GetGrain<IReadModelsManager>(EventStore).Returns(manager);
        manager.RegisterSingle(Arg.Any<Definition>()).Returns(Task.FromException(_refusal));
        services.AddSingleton(Substitute.For<IReadModelReadBindings>());
        services.AddSingleton(Substitute.For<IExpandoObjectConverter>());
        services.AddSingleton(Substitute.For<IReducerMediator>());
        services.AddSingleton(Substitute.For<IProjectionChangesetMediator>());
        services.AddSingleton(Substitute.For<ILocalSiloDetails>());
        services.AddSingleton(Substitute.For<IReadModelsCompliance>());
        services.AddSingleton(Substitute.For<IMaterializedReadModelStore>());
        services.AddSingleton(new JsonSerializerOptions());
        services.AddSingleton(Substitute.For<INamespaceCasing>());
        services.AddSingleton(Substitute.For<IReadModelSinkProvenance>());
        services.AddSingleton(Substitute.For<IEventCompliance>());
        services.AddSingleton(Substitute.For<IRegistrationTelemetry>());
    }

    async Task Because()
    {
        var client = _channel.CreateGrpcService<IReadModels>();
        var headers = new Metadata { { "authorization", $"Bearer {_token}" } };
        var context = new CallContext(new CallOptions(headers, cancellationToken: TestContext.Current.CancellationToken));
        _error = await Catch.Exception(() => client.RegisterSingle(
            new()
            {
                EventStore = EventStore,
                ReadModel = new()
                {
                    Type = new() { Identifier = "customers", Generation = 1 },
                    ContainerName = "customers",
                    DisplayName = "Customers",
                    ObserverType = ReadModelObserverType.Projection,
                    ObserverIdentifier = "customers",
                    Schema = "{\"type\":\"object\"}",
                    Sink = new()
                    {
                        TypeId = WellKnownSinkTypes.ExternalService,
                        ExternalService = new() { Service = ServiceName, Upsert = "Put", Remove = "Delete", Read = "Get" }
                    }
                }
            },
            context)) as RpcException;
    }

    [Fact] void should_answer_with_a_failed_precondition() => _error.StatusCode.ShouldEqual(StatusCode.FailedPrecondition);
    [Fact] void should_explain_the_refusal() => _error.Status.Detail.ShouldEqual(_refusal.Message);
}
