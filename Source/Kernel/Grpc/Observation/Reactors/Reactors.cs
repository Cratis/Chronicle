// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Reactive.Linq;
using System.Text.Json;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.Events;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;
using ObserverType = Cratis.Chronicle.Concepts.Observation.ObserverType;

namespace Cratis.Chronicle.Services.Observation.Reactors;

/// <summary>
/// Represents an implementation of <see cref="IReactors"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="Observers"/> class.
/// </remarks>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="clientReactorSubscriptions"><see cref="IClientReactorSubscriptions"/> for the subscription of each connected client reactor.</param>
/// <param name="reactorMediator"><see cref="IReactorMediator"/> for observing actual events as they are made available.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="jsonSerializerOptions"><see cref="JsonSerializerOptions"/> for serialization.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for how often to check the subscription of a connected client.</param>
/// <param name="connectionOwnership"><see cref="IConnectionOwnership"/> telling which caller opened each connection.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="registrationGate">The silo-wide gate for observer registrations.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
/// <param name="siloSupervisor">The <see cref="ISiloSupervisor"/> that runs the checks of client subscriptions.</param>
/// <param name="dormantObservers">The <see cref="IDormantObservers"/> that confirms a subscription without waking a dormant observer; none means every check calls the observer.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
internal sealed class Reactors(
    IGrainFactory grainFactory,
    IClientReactorSubscriptions clientReactorSubscriptions,
    IReactorMediator reactorMediator,
    IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    [FromKeyedServices(WellKnown.MeterName)] IActivitySource<Reactors> activitySource,
    IOptions<ChronicleOptions> options,
    IConnectionOwnership connectionOwnership,
    ILogger<Reactors> logger,
    IObserverRegistrationGate registrationGate,
    INamespaceCasing namespaceCasing,
    ISiloSupervisor siloSupervisor,
    IDormantObservers? dormantObservers = null,
    IRegistrationTelemetry? telemetry = null) : IReactors
{
    /// <inheritdoc/>
    public IObservable<EventsToObserve> Observe(IObservable<ReactorMessage> messages, CallContext context = default)
    {
        logger.Observe();
        var caller = ConnectionCallers.From(context, options.Value);

        var registrationTcs = new TaskCompletionSource<RegisterReactor>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handshake = telemetry is null ? null : new RegistrationTelemetry.StreamHandshake(telemetry, RegistrationKind.Reactors);
        var pendingDeliveries = new PendingDeliveries<ObserverSubscriberResult>();
        IClientReactorSubscription clientObserver = null!;

        var messagesSubscription = messages.Subscribe(message =>
        {
            switch (message.Content.Value)
            {
                case RegisterReactor register:
                    handshake?.Receive();
                    if (SystemStoreGuard.RegistrationRefusal(new(register.EventStore, register.Namespace, register.Reactor.ReactorId, register.Reactor.EventSequenceId, register.ConnectionId)) is { } refusal)
                    {
                        if (registrationTcs.TrySetException(refusal))
                        {
                            handshake?.Complete(RegistrationOutcome.Refused);
                        }

                        break;
                    }

                    _ = VerifyRegistration(register);
                    break;

                case ReactorResult result:
                    foreach (var (partition, subscriberResult) in ToSubscriberResults(result))
                    {
                        if (!pendingDeliveries.TryComplete(result.DeliveryId, partition, subscriberResult))
                        {
                            logger.UnknownDeliveryResult(result.DeliveryId, partition);
                        }
                    }

                    break;
            }
        });

        var connectionId = ConnectionId.NotSet;
        var observerId = ObserverId.Unspecified;
        var eventStoreName = EventStoreName.NotSet;
        var namespaceName = EventStoreNamespaceName.NotSet;
        IObserver<EventsToObserve>? observableObserver = null;
        (ReactorEventsObserver? deliver, ReactorReplayObserver? replay) = (null, null);
        ReactorPageObserver? deliverPage = null;
        var observable = Observable.Create<EventsToObserve>(async (observer, cancellationToken) =>
        {
            observableObserver = observer;
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, context.CancellationToken);

            try
            {
                var registration = await registrationTcs.Task.WaitAsync(cancellation.Token);
                registration.Namespace = (await namespaceCasing.Canonicalize(registration.EventStore, registration.Namespace)).Value;
                connectionId = registration.ConnectionId;
                observerId = registration.Reactor.ReactorId;
                eventStoreName = registration.EventStore;
                namespaceName = registration.Namespace;

                logger.Subscribing(
                    registration.Reactor.ReactorId,
                    registration.EventStore,
                    registration.Namespace,
                    registration.Reactor.EventSequenceId,
                    registration.ConnectionId);

                var key = new ConnectedObserverKey(
                    registration.Reactor.ReactorId,
                    registration.EventStore,
                    registration.Namespace,
                    registration.Reactor.EventSequenceId,
                    registration.ConnectionId);

                var deliversPages = registration.PageDelivery?.Enabled == true;
                deliver = (partition, events, tcs, deliverWithin, origin) =>
                {
                    var deliveryId = pendingDeliveries.Add(partition, tcs);
                    var eventsToObserve = events.Select(_ => _.ToContract(jsonSerializerOptions)).ToArray();
                    var message = new EventsToObserve
                    {
                        DeliveryId = deliveryId,
                        DeliverWithinMilliseconds = DeliveryDeadlines.ToMilliseconds(deliverWithin),
                        Origin = origin.ToContract()
                    };

                    if (deliversPages)
                    {
                        message.Partitions = [new PartitionEvents { Partition = partition.Value.ToString()!, Events = eventsToObserve }];
                    }
                    else
                    {
                        message.Partition = partition.Value.ToString()!;
                        message.Events = eventsToObserve;
                    }

                    observer.OnNext(message);
                };
                if (deliversPages)
                {
                    deliverPage = (batches, completions, deliverWithin, origin) =>
                    {
                        var deliveryId = pendingDeliveries.AddPage(completions.ToDictionary(_ => (Cratis.Chronicle.Concepts.Events.EventSourceId)_.Key, _ => _.Value));
                        observer.OnNext(new EventsToObserve
                        {
                            DeliveryId = deliveryId,
                            DeliverWithinMilliseconds = DeliveryDeadlines.ToMilliseconds(deliverWithin),
                            Origin = origin.ToContract(),
                            Partitions =
                            [
                                .. batches.Select(batch => new PartitionEvents
                                {
                                    Partition = batch.Partition.Value.ToString()!,
                                    Events = batch.Events.Select(_ => _.ToContract(jsonSerializerOptions)).ToArray()
                                })
                            ]
                        });
                    };
                }

                replay = (replayState, partition) => observer.OnNext(new EventsToObserve { Partition = partition, ReplayState = (Contracts.Observation.ReplayState)replayState });

                reactorMediator.Subscribe(
                    registration.Reactor.ReactorId,
                    registration.ConnectionId,
                    registration.EventStore,
                    registration.Namespace,
                    deliver);

                if (deliverPage is not null)
                {
                    reactorMediator.SubscribePages(
                        registration.Reactor.ReactorId,
                        registration.ConnectionId,
                        registration.EventStore,
                        registration.Namespace,
                        deliverPage,
                        registration.PageDelivery.ToChronicle());
                }

                reactorMediator.SubscribeReplayNotifications(
                    registration.Reactor.ReactorId,
                    registration.ConnectionId,
                    registration.EventStore,
                    registration.Namespace,
                    replay);

                var definition = registration.Reactor.ToChronicle() with { PageDelivery = registration.PageDelivery.ToChronicle() };
                ObserverRegistrationGateLease gate;
                using (RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.Reactors, RegistrationTelemetry.PhaseName.Admitting))
                {
                    gate = await ObserverRegistrationGateLease.Enter(registrationGate, cancellation.Token);
                }

                using (gate)
                {
                    // The parent is the long-lived Observe request, which the server deliberately does not trace.
                    var requestActivity = Activity.Current;
                    Activity.Current = null;
                    try
                    {
                        using var span = activitySource.Register();
                        span?.Activity?.Tag(key, ObserverType.Reactor);
                        clientObserver = clientReactorSubscriptions.Create(key);
                        var reactor = clientObserver;
                        using var subscribing = RegistrationTelemetry.StartPhase(telemetry, RegistrationKind.Reactors, RegistrationTelemetry.PhaseName.Subscribing);
                        await ObserverRegistrationEstablishment.Establish(
                            () => reactor.SetDefinitionAndSubscribe(definition),
                            (attempt, _) => logger.SubscribingTimedOut(registration.Reactor.ReactorId, registration.ConnectionId, attempt),
                            () => gate.Reenter(cancellation.Token),
                            cancellation.Token);
                    }
                    finally
                    {
                        Activity.Current = requestActivity;
                    }
                }

                handshake?.Complete(RegistrationOutcome.Applied);
                var observerGrain = grainFactory.GetGrain<IObserver>(new ObserverKey(key.ObserverId, key.EventStore, key.Namespace, key.EventSequenceId));
                await ClientSubscriptionKeeper.KeepWhileConnected(
                    () => ClientSubscriptionKeeper.KeepSubscription(
                        ClientSubscriptionKeeper.ConfirmFromDurableSubscription(
                            ClientSubscriptionKeeper.ConfirmFromObserver(clientObserver.IsSubscriptionIntact, observerGrain, registration.ConnectionId),
                            dormantObservers,
                            key),
                        () => clientObserver.KeepSubscription(definition)),
                    SubscriptionCheckSchedule.From(options.Value),
                    siloSupervisor,
                    registration.ConnectionId,
                    logger,
                    cancellation.Token);

                logger.Disconnected(
                    registration.Reactor.ReactorId,
                    registration.EventStore,
                    registration.Namespace,
                    registration.Reactor.EventSequenceId,
                    registration.ConnectionId);
            }
            catch (OperationCanceledException)
            {
                handshake?.Complete(RegistrationOutcome.Cancelled);
                logger.DisconnectedUngracefully(observerId, connectionId);
                observer.OnCompleted();
            }
            catch (Exception ex)
            {
                handshake?.Complete(ex is RpcException { StatusCode: StatusCode.PermissionDenied or StatusCode.InvalidArgument }
                    ? RegistrationOutcome.Refused
                    : RegistrationOutcome.Failed);
                logger.Disengage(observerId, connectionId, ex);
                context.RecordFailure(ex);
                observer.OnError(ex);
            }
            finally
            {
                messagesSubscription.Dispose();
                var ownsRegistration = DisconnectStream((observerId, connectionId, eventStoreName, namespaceName), deliver, replay);
                pendingDeliveries.Disconnect(ObserverSubscriberResult.Disconnected());
                await ReleaseRegistration(clientObserver, observerId, connectionId, ownsRegistration);
                clientObserver = null!;
            }
        });

        CancellationTokenRegistration? register = null;

        register = context.CancellationToken.Register(() =>
        {
            handshake?.Complete(RegistrationOutcome.Cancelled);
            logger.ObserverStreamDisconnected(observerId, connectionId);
            pendingDeliveries.Disconnect(ObserverSubscriberResult.Disconnected());
            observableObserver?.OnCompleted();
            DisconnectStream((observerId, connectionId, eventStoreName, namespaceName), deliver, replay);

            register?.Dispose();
        });

        return MonitorRegistration(observable, registrationTcs.Task, context, (messagesSubscription, register));

        async Task VerifyRegistration(RegisterReactor registration)
        {
            try
            {
                var verification = connectionOwnership.Verify(grainFactory, registration.ConnectionId, caller.Owner, options.Value.Clustering.ResponseTimeout, cancellationToken: context.CancellationToken);
#pragma warning disable MA0042 // Result is read only after successful synchronous completion; the hot path must not block or allocate.
                var access = verification.IsCompletedSuccessfully ? verification.Result : await verification;
#pragma warning restore MA0042
                if (access == ConnectionAccessOutcome.Unverifiable)
                {
                    logger.ConnectionOwnershipUnverifiable(registration.ConnectionId);
                    if (registrationTcs.TrySetException(new RpcException(new Status(StatusCode.Unavailable, "The connection could not be verified."))))
                    {
                        handshake?.Complete(RegistrationOutcome.Failed);
                    }

                    return;
                }
                if (access == ConnectionAccessOutcome.Denied)
                {
                    logger.ConnectionNotAvailableToCaller(registration.ConnectionId);
                    if (registrationTcs.TrySetException(new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller."))))
                    {
                        handshake?.Complete(RegistrationOutcome.Refused);
                    }

                    return;
                }

                logger.Registering(registration.Reactor.ReactorId, registration.EventStore, registration.Namespace, registration.Reactor.EventSequenceId, registration.ConnectionId);
                await SystemStoreGuard.CompleteRegistration(context, registration.EventStore, registration.Namespace, StoreAccess.Read | StoreAccess.Manage, registrationTcs, registration);
                if (registrationTcs.Task.Exception?.InnerException is { } error)
                {
                    handshake?.Complete(error is RpcException { StatusCode: StatusCode.PermissionDenied }
                        ? RegistrationOutcome.Refused
                        : RegistrationOutcome.Failed);
                }
            }
            catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
            {
                if (registrationTcs.TrySetCanceled(context.CancellationToken))
                {
                    handshake?.Complete(RegistrationOutcome.Cancelled);
                }
            }
            catch (Exception exception)
            {
                if (registrationTcs.TrySetException(exception))
                {
                    handshake?.Complete(RegistrationOutcome.Failed);
                }
            }
        }
    }

    /// <inheritdoc/>
    public async Task<HasReactorResponse> HasReactor(HasReactorRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.ReactorId), StoreAccess.Read, namespaceAddressed: false);
        var eventStore = storage.GetEventStore(request.EventStore);
        var exists = await eventStore.Reactors.Has(new(request.ReactorId));

        if (!exists)
        {
            return new HasReactorResponse { Exists = false, EventSequenceId = null };
        }

        var definition = await eventStore.Reactors.Get(new(request.ReactorId));
        return new HasReactorResponse { Exists = true, EventSequenceId = definition.EventSequenceId.Value };
    }

    static IObservable<EventsToObserve> MonitorRegistration(IObservable<EventsToObserve> source, Task<RegisterReactor> registration, CallContext context, (IDisposable Messages, CancellationTokenRegistration? Registration) lifetime) =>
        Observable.FromAsync(() => registration.WaitAsync(context.CancellationToken))
            .Catch<RegisterReactor, OperationCanceledException>(_ => Observable.Empty<RegisterReactor>())
            .SelectMany(arguments => StoreCapabilityGuard.EndWhenRevoked(source, context, arguments.EventStore, arguments.Namespace, StoreAccess.Read | StoreAccess.Manage))
            .Finally(() =>
            {
                lifetime.Messages.Dispose();
                lifetime.Registration?.Dispose();
            });

    IEnumerable<(string Partition, ObserverSubscriberResult Result)> ToSubscriberResults(ReactorResult result) =>
        result.Partitions.Count > 0
            ? result.Partitions.Select(_ => (_.Partition, _.ToObserverSubscriberResult(TimeProvider.System)))
            : [(result.Partition, ObservationResultConverters.ToObserverSubscriberResult(result.State, result.LastSuccessfulObservation, result.ExceptionMessages, result.ExceptionStackTrace, result.RetryAfterMilliseconds, TimeProvider.System))];

    bool DisconnectStream(
        (ObserverId ObserverId, ConnectionId ConnectionId, EventStoreName EventStore, EventStoreNamespaceName Namespace) key,
        ReactorEventsObserver? deliver,
        ReactorReplayObserver? replay) =>
        deliver is null || replay is null || reactorMediator.Disconnected(key.ObserverId, key.ConnectionId, key.EventStore, key.Namespace, deliver, replay);

    async Task ReleaseRegistration(IClientReactorSubscription? clientObserver, ObserverId observerId, ConnectionId connectionId, bool ownsRegistration)
    {
        if (clientObserver is null)
        {
            return;
        }

        if (ownsRegistration)
        {
            await clientObserver.Unsubscribe();
            return;
        }

        logger.StreamReplacedKeepingSubscription(observerId, connectionId);
    }
}
