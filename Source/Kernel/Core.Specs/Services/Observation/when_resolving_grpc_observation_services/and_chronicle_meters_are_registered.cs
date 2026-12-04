// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Supervision;
using Microsoft.Extensions.DependencyInjection;
using ReactorsService = Cratis.Chronicle.Services.Observation.Reactors.Reactors;
using ReducersService = Cratis.Chronicle.Services.Observation.Reducers.Reducers;

namespace Cratis.Chronicle.Services.Observation.when_resolving_grpc_observation_services;

public class and_chronicle_meters_are_registered : Specification
{
    ServiceProvider _serviceProvider;
    IObserverRegistrationGate _firstGate;
    IObserverRegistrationGate _secondGate;
    ISubscriberCallTelemetry _firstSubscriberTelemetry;
    ISubscriberCallTelemetry _secondSubscriberTelemetry;
    Exception? _reactorsException;
    Exception? _reducersException;

    void Establish()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(NamespaceCasingContext.Create());
        services.AddChronicleMeters();
        services.AddSingleton(Substitute.For<IGrainFactory>());
        services.AddSingleton(Substitute.For<IReactorMediator>());
        services.AddSingleton(Substitute.For<IReducerMediator>());
        services.AddSingleton(Substitute.For<IClientReactorSubscriptions>());
        services.AddSingleton(Substitute.For<IClientReducerSubscriptions>());
        services.AddSingleton(Substitute.For<IStorage>());
        services.AddSingleton(Substitute.For<IReadModelSinkProvenance>());
        services.AddSingleton(Substitute.For<Cratis.Chronicle.Clients.IConnectionOwnership>());
        services.AddSingleton(Substitute.For<IExpandoObjectConverter>());
        services.AddSingleton(new JsonSerializerOptions());
        services.AddSingleton<IObserverRegistrationGate, ObserverRegistrationGate>();
        services.AddSingleton<ISiloSupervisor>(NoSiloSupervisor.Instance);
        services.AddSingleton<ReactorsService>();
        services.AddSingleton<ReducersService>();

        _serviceProvider = services.BuildServiceProvider();
    }

    void Because()
    {
        _firstGate = _serviceProvider.GetRequiredService<IObserverRegistrationGate>();
        using var scope = _serviceProvider.CreateScope();
        _secondGate = scope.ServiceProvider.GetRequiredService<IObserverRegistrationGate>();
        _firstSubscriberTelemetry = _serviceProvider.GetRequiredService<ISubscriberCallTelemetry>();
        _secondSubscriberTelemetry = scope.ServiceProvider.GetRequiredService<ISubscriberCallTelemetry>();
        try
        {
            _ = _serviceProvider.GetRequiredService<ReactorsService>();
        }
        catch (Exception ex)
        {
            _reactorsException = ex;
        }

        try
        {
            _ = _serviceProvider.GetRequiredService<ReducersService>();
        }
        catch (Exception ex)
        {
            _reducersException = ex;
        }
    }

    void Destroy() => _serviceProvider.Dispose();

    [Fact] void should_share_one_subscriber_call_recorder_across_scopes() => ReferenceEquals(_firstSubscriberTelemetry, _secondSubscriberTelemetry).ShouldBeTrue();
    [Fact] void should_resolve_reactors_service() => _reactorsException.ShouldBeNull();
    [Fact] void should_resolve_reducers_service() => _reducersException.ShouldBeNull();
    [Fact] void should_resolve_the_registration_gate() => _firstGate.ShouldNotBeNull();
    [Fact] void should_share_one_registration_gate_across_scopes() => ReferenceEquals(_secondGate, _firstGate).ShouldBeTrue();
}
