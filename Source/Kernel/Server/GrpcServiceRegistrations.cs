// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Grpc.AspNetCore.Server;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc.Server;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Extension methods for working with the Grpc services.
/// </summary>
public static class GrpcServiceRegistrations
{
    /// <summary>
    /// Add all Grpc services to the service collection.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddGrpcServices(this IServiceCollection services)
    {
        // Stateless, so one instance serves every call rather than grpc-dotnet activating one per call.
        services.AddSingleton<StreamingCallInterceptor>();
        services.AddCodeFirstGrpc(options =>
        {
            options.EnableDetailedErrors = true;
            options.Interceptors.Add<StreamingCallInterceptor>();
        });
        services.AddOptions<GrpcServiceOptions>().Configure<IOptions<ChronicleOptions>>((grpc, chronicle) =>
        {
            // Without this the server keeps ASP.NET Core's 4 MB receive limit while the clients allow themselves 100 MB.
            grpc.MaxReceiveMessageSize = chronicle.Value.MaxReceiveMessageSize;
            grpc.MaxSendMessageSize = chronicle.Value.MaxSendMessageSize;
        });
        services.AddGeneratedGrpcServices();

        // Everything below is still hand-written, either because the area has not been converted to Arc
        // artifacts yet or because it cannot be - see NonDerivedGrpcServices in Core.csproj, and the
        // streaming services, whose server-to-client lifetime no command or query describes.
        services.AddSingleton<Contracts.Compliance.ICompliance, Services.Compliance.ComplianceService>();
        services.AddSingleton<Contracts.Events.Constraints.IConstraints, Services.Events.Constraints.Constraints>();
        services.TryAddSingleton<Services.Clients.OpenConnections>();
        services.TryAddSingleton<Services.RefusalLogThrottle>();
        services.AddSingleton<Contracts.Clients.IConnectionService, Services.Clients.ConnectionService>();
        services.AddSingleton<Contracts.Observation.IObservers, Services.Observation.Observers>();
        services.AddSingleton<Contracts.Observation.IFailedPartitions, Services.Observation.FailedPartitions>();
        services.AddSingleton<Contracts.Observation.Reactors.IReactors, Services.Observation.Reactors.Reactors>();
        services.AddSingleton<Contracts.Observation.Reducers.IReducers, Services.Observation.Reducers.Reducers>();
        services.AddSingleton<Contracts.Observation.Multiplexed.IMultiplexedObservation, Services.Observation.Multiplexed.MultiplexedObservation>();
        services.AddSingleton<Contracts.Observation.EventStoreSubscriptions.IEventStoreSubscriptions, Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions>();
        services.AddSingleton<Contracts.Projections.IProjections, Services.Projections.Projections>();
#if DEVELOPMENT
        services.TryAddSingleton<Storage.Sinks.ISinkProvenanceCache, Storage.Sinks.DevelopmentSinkProvenanceCache>();
#else
        services.TryAddSingleton<Storage.Sinks.ISinkProvenanceCache, Storage.Sinks.SinkProvenanceCache>();
#endif
        services.TryAddSingleton<ReadModels.IReadModelReadBindings, ReadModels.ReadModelReadBindings>();
        services.AddSingleton<Contracts.ReadModels.IReadModels, Services.ReadModels.ReadModels>();
        services.AddSingleton<Contracts.ReadModels.IMaterializedReadModels, Services.ReadModels.MaterializedReadModels>();
        services.AddSingleton<Contracts.Host.IServer, Services.Host.Server>();
        services.AddSingleton<Contracts.Federation.IFederationServe, Services.Federation.FederationServe>();

        return services;
    }

    /// <summary>
    /// Map all Grpc services and expose them on the endpoint.
    /// </summary>
    /// <param name="app"><see cref="IApplicationBuilder"/> to add to.</param>
    /// <returns><see cref="IApplicationBuilder"/> for continuation.</returns>
    public static IApplicationBuilder MapGrpcServices(this IApplicationBuilder app)
    {
        // The server never resolves the in-process service facade that otherwise publishes these. Without them, a service
        // called while handling an HTTP request cannot find that request, and refuses administrators the System event store.
        app.ApplicationServices.GetRequiredService<Services.InProcessServicesLease>().Publish(app.ApplicationServices);

        app.UseEndpoints(_ =>
        {
            _.MapGeneratedGrpcServices();

            _.MapGrpcService<Services.Compliance.ComplianceService>();
            _.MapGrpcService<Services.Events.Constraints.Constraints>();
            _.MapGrpcService<Services.Clients.ConnectionService>();
            _.MapGrpcService<Services.Observation.Observers>();
            _.MapGrpcService<Services.Observation.FailedPartitions>();
            _.MapGrpcService<Services.Observation.Reactors.Reactors>();
            _.MapGrpcService<Services.Observation.Reducers.Reducers>();
            _.MapGrpcService<Services.Observation.Multiplexed.MultiplexedObservation>();
            _.MapGrpcService<Services.Observation.EventStoreSubscriptions.EventStoreSubscriptions>();
            _.MapGrpcService<Services.Projections.Projections>();
            _.MapGrpcService<Services.ReadModels.ReadModels>();
            _.MapGrpcService<Services.ReadModels.MaterializedReadModels>();
            _.MapGrpcService<Services.Host.Server>();
            _.MapGrpcService<Services.Federation.FederationServe>();
        });

        return app;
    }
}
