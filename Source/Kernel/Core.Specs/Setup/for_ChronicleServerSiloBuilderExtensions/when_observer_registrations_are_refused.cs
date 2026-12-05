// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Text.Json;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Services.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReactorService = Cratis.Chronicle.Services.Observation.Reactors.Reactors;
using ReducerService = Cratis.Chronicle.Services.Observation.Reducers.Reducers;

namespace Cratis.Chronicle.Setup.for_ChronicleServerSiloBuilderExtensions;

public class when_observer_registrations_are_refused : Specification
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    ServiceProvider _services;

    void Establish() => _services = new ServiceCollection()
        .AddLogging()
        .AddSingleton(Options.Create(new ChronicleOptions()))
        .AddSingleton(_telemetry)
        .AddSingleton(Substitute.For<IStorage>())
        .AddSingleton(Substitute.For<IClientReactorSubscriptions>())
        .AddSingleton(Substitute.For<IReactorMediator>())
        .AddSingleton(Substitute.For<IClientReducerSubscriptions>())
        .AddSingleton(Substitute.For<IReducerMediator>())
        .AddSingleton(Substitute.For<IConnectionOwnership>())
        .AddSingleton(Substitute.For<IObserverRegistrationGate>())
        .AddSingleton(Substitute.For<INamespaceCasing>())
        .AddSingleton(Substitute.For<ISiloSupervisor>())
        .AddSingleton(Substitute.For<IDormantObservers>())
        .AddSingleton(Substitute.For<IReadModelSinkProvenance>())
        .AddSingleton(Substitute.For<IConnectionReservationVerifier>())
        .AddKeyedSingleton<IActivitySource<ReactorService>>(WellKnown.MeterName, (_, _) => new ActivitySource<ReactorService>())
        .AddKeyedSingleton<IActivitySource<ReducerService>>(WellKnown.MeterName, (_, _) => new ActivitySource<ReducerService>())
        .BuildServiceProvider();

    async Task Because()
    {
        var grains = Substitute.For<IGrainFactory>();
        var json = new JsonSerializerOptions();
        var reactors = ChronicleServerSiloBuilderExtensions.CreateReactors(_services, grains, json);
        var reducers = ChronicleServerSiloBuilderExtensions.CreateReducers(_services, grains, Substitute.For<IExpandoObjectConverter>(), json);

        // System store registration is refused before either stream needs a grain or a client connection.
        var reactorRegistration = new ReactorMessage(new(new RegisterReactor
        {
            ConnectionId = "connection",
            EventStore = EventStoreName.System,
            Namespace = "namespace",
            Reactor = new ReactorDefinition { ReactorId = "reactor", EventSequenceId = "event-log" }
        }));
        var reducerRegistration = new ReducerMessage(new(new RegisterReducer
        {
            ConnectionId = "connection",
            EventStore = EventStoreName.System,
            Namespace = "namespace",
            Reducer = new ReducerDefinition { ReducerId = "reducer", EventSequenceId = "event-log", ReadModel = "model" }
        }));

        await Task.WhenAll(
            reactors.Observe(Observable.Return(reactorRegistration)).Materialize().ToTask(),
            reducers.Observe(Observable.Return(reducerRegistration)).Materialize().ToTask()).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(RegistrationKind.Reactors)]
    [InlineData(RegistrationKind.Reducers)]
    public void should_record_the_refused_registration(RegistrationKind kind) =>
        _telemetry.Received(1).Outcome(kind, KernelRegistrationOutcome.Refused);

    void Destroy() => _services?.Dispose();
}
