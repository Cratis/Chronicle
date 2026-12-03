// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Reactive.Threading.Tasks;
using System.Text.Json;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_a_reducer_registers_on_a_connection_another_caller_owns : Specification
{
    IReadModel _definitionGrain;
    IClientReducerSubscriptions _subscriptions;
    IReducerMediator _mediator;
    Reducers _reducers;
    Exception _error;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        _definitionGrain = Substitute.For<IReadModel>();
        grainFactory.GetGrain<IReadModel>(Arg.Any<string>()).Returns(_definitionGrain);
        grainFactory.ClearReceivedCalls();
        _subscriptions = Substitute.For<IClientReducerSubscriptions>();
        _mediator = Substitute.For<IReducerMediator>();
        _reducers = new Reducers(
            grainFactory,
            _subscriptions,
            _mediator,
            Substitute.For<IExpandoObjectConverter>(),
            new JsonSerializerOptions(),
            new ActivitySource<Reducers>(),
            Options.Create(new ChronicleOptions()),
            Substitute.For<IConnectionOwnership>(),
            NullLogger<Reducers>.Instance,
            Substitute.For<IObserverRegistrationGate>(),
            NamespaceCasingContext.Create(),
            NoSiloSupervisor.Instance,
            Substitute.For<Cratis.Chronicle.ReadModels.IReadModelSinkProvenance>());
    }

    async Task Because()
    {
        using var messages = new Subject<ReducerMessage>();
        var observed = _reducers.Observe(messages).ToTask();

        messages.OnNext(new ReducerMessage(new Contracts.Primitives.OneOf<RegisterReducer, ReducerResult>(new RegisterReducer
        {
            ConnectionId = "connection",
            EventStore = "application",
            Namespace = "namespace",
            Reducer = new ReducerDefinition { ReducerId = "reducer", EventSequenceId = "event-log", ReadModel = "read-model" }
        })));
        _error = await Catch.Exception(() => observed.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact] void should_refuse_with_permission_denied() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.PermissionDenied);

    [Fact]
    void should_send_the_connection_refusal_detail()
    {
        // The client matches the exact status and detail from deployed kernels.
        ((RpcException)_error).Status.Detail.ShouldEqual("The connection is not available to the caller.");
    }

    [Fact] void should_not_create_a_subscription() => _subscriptions.DidNotReceive().Create(Arg.Any<ConnectedObserverKey>());
    [Fact] void should_not_resolve_the_definition() => _definitionGrain.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_reach_the_mediator() => _mediator.ReceivedCalls().ShouldBeEmpty();
}
