// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_completes;

public class and_the_client_lifetime_ends_while_connecting : given.a_reactor_reconnecting_asynchronously
{
    bool _wasWaiting;

    protected override IChronicleConnection CreateConnection() =>
        Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IGetServicesAsynchronously>();

    protected override void ConfigureConnection()
    {
        // Use the registry from all_dependencies so this reconnect observes the injected client lifetime.
        _reconnectedServices.Reactors.Returns(_reconnectedReactors);
        _reconnectedReactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<EventsToObserve>());
        var connection = (IGetServicesAsynchronously)_eventStore.Connection;
        var acquisition = connection.GetServices(Arg.Any<CancellationToken>());
        acquisition.Returns(call => GetServices(call.Arg<CancellationToken>()));
    }

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _wasWaiting = !reconnect.IsCompleted;
        await _clientLifetime.CancelAsync();
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_have_cancelled_during_the_wait() => _wasWaiting.ShouldBeTrue();
    [Fact] void should_not_register_again() => (_registrationsAfterCompletion + ReconnectedRegistrations).ShouldEqual(0);
}
