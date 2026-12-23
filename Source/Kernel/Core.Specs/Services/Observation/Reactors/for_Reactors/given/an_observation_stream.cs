// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Services.Observation.Reactors.for_Reactors.given;

public class an_observation_stream : Specification
{
    protected readonly Subject<ReactorMessage> _messages = new();
    protected readonly List<EventsToObserve> _deliveries = [];
    protected ReactorEventsObserver _deliver;
    protected ReactorPageObserver _deliverPage;
    IDisposable _subscription;

    private protected virtual IActivitySource<Reactors> CreateActivitySource() => new ActivitySource<Reactors>();

    protected virtual PageDelivery? PageDelivery => null;

    async Task Establish()
    {
        var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pagesSubscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediator = Substitute.For<IReactorMediator>();
        mediator.Disconnected(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReactorEventsObserver>(), Arg.Any<ReactorReplayObserver>()).Returns(true);
        mediator.When(_ => _.Subscribe(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReactorEventsObserver>()))
            .Do(call =>
            {
                _deliver = call.Arg<ReactorEventsObserver>();
                subscribed.TrySetResult();
            });
        mediator.When(_ => _.SubscribePages(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReactorPageObserver>(), Arg.Any<Concepts.Observation.PageDeliveryDefinition>()))
            .Do(call =>
            {
                _deliverPage = call.Arg<ReactorPageObserver>();
                pagesSubscribed.TrySetResult();
            });
        var reactors = new Reactors(
            Substitute.For<IGrainFactory>(),
            Substitute.For<IClientReactorSubscriptions>(),
            mediator,
            Substitute.For<IStorage>(),
            new JsonSerializerOptions(),
            CreateActivitySource(),
            Options.Create(new ChronicleOptions()),
            AllowingConnectionOwnership.Create(),
            NullLogger<Reactors>.Instance,
            Substitute.For<IObserverRegistrationGate>(),
            NamespaceCasingContext.Create(),
            NoSiloSupervisor.Instance);
        _subscription = reactors.Observe(_messages).Subscribe(_deliveries.Add);
        _messages.OnNext(new(new(new RegisterReactor
        {
            ConnectionId = "connection",
            EventStore = "store",
            Namespace = "namespace",
            PageDelivery = PageDelivery,
            Reactor = new Contracts.Observation.Reactors.ReactorDefinition { ReactorId = "reactor", EventSequenceId = "event-log" }
        })));
        await subscribed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (PageDelivery is not null)
        {
            await pagesSubscribed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    protected void Reply(ulong deliveryId = 0) => _messages.OnNext(new(new(new ReactorResult
    {
        Partition = "partition",
        DeliveryId = deliveryId,
        State = ObservationState.Success,
        LastSuccessfulObservation = 12,
        ExceptionStackTrace = string.Empty
    })));

    void Destroy()
    {
        _subscription.Dispose();
        _messages.Dispose();
    }
}
