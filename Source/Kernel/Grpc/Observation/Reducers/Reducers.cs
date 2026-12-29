// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Dynamic;
using System.Reactive.Linq;
using System.Text.Json;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.Events;
using Cratis.Chronicle.Supervision;
using Cratis.Traces;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;
using ObserverType = Cratis.Chronicle.Concepts.Observation.ObserverType;
using ReduceOperationMessage = Cratis.Chronicle.Contracts.Observation.Reducers.ReduceOperationMessage;

namespace Cratis.Chronicle.Services.Observation.Reducers;

/// <summary>
/// Represents an implementation of <see cref="IReducers"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="Observers"/> class.
/// </remarks>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="clientReducerSubscriptions"><see cref="IClientReducerSubscriptions"/> for the subscription of each connected client reducer.</param>
/// <param name="reducerMediator"><see cref="IReducerMediator"/> for observing actual events as they are made available.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting to and from <see cref="ExpandoObject"/>.</param>
/// <param name="jsonSerializerOptions"><see cref="JsonSerializerOptions"/> for serialization.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for how often to check the subscription of a connected client.</param>
/// <param name="connectionOwnership"><see cref="IConnectionOwnership"/> telling which caller opened each connection.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="registrationGate">The silo-wide gate for observer registrations.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
/// <param name="siloSupervisor">The <see cref="ISiloSupervisor"/> that runs the checks of client subscriptions.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="dormantObservers">The <see cref="IDormantObservers"/> that confirms a subscription without waking a dormant observer; none means every check calls the observer.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
/// <param name="reservationVerifier">The silo-wide verifier for pending reservation checks.</param>
internal sealed class Reducers(
    IGrainFactory grainFactory,
    IClientReducerSubscriptions clientReducerSubscriptions,
    IReducerMediator reducerMediator,
    IExpandoObjectConverter expandoObjectConverter,
    JsonSerializerOptions jsonSerializerOptions,
    [FromKeyedServices(WellKnown.MeterName)] IActivitySource<Reducers> activitySource,
    IOptions<ChronicleOptions> options,
    IConnectionOwnership connectionOwnership,
    ILogger<Reducers> logger,
    IObserverRegistrationGate registrationGate,
    INamespaceCasing namespaceCasing,
    ISiloSupervisor siloSupervisor,
    IReadModelSinkProvenance provenance,
    IDormantObservers? dormantObservers = null,
    IRegistrationTelemetry? telemetry = null,
    IConnectionReservationVerifier? reservationVerifier = null) : IReducers
{
    /// <summary>
    /// The size, in characters, of a reducer's serialized state from which each reduce is reported as expensive.
    /// </summary>
    /// <remarks>
    /// Every reduce sends the whole current state to the client, so the cost of a reduce grows with the read model.
    /// </remarks>
    internal const int LargeStateWarningThreshold = 8 * 1024 * 1024;

    /// <summary>
    /// The most partitions per stream the kernel remembers a returned state fingerprint for. The client side cache is larger
    /// so the kernel never assumes the client holds a state the client has already evicted.
    /// </summary>
    internal const int MaxCachedStateFingerprints = 50_000;

    /// <inheritdoc/>
    public IObservable<ReduceOperationMessage> Observe(IObservable<ReducerMessage> messages, CallContext context = default)
    {
        logger.Observe();
        var caller = ConnectionCallers.From(context, options.Value);

        var handshake = new ObserverRegistrationHandshake<RegisterReducer>(telemetry, RegistrationKind.Reducers);
        var pendingDeliveries = new PendingDeliveries<ReducerSubscriberResult>();
        IClientReducerSubscription? clientObserver = null;
        var stateFingerprints = new ReducerStateFingerprints(MaxCachedStateFingerprints);

        // The read model definition will be populated once the reducer is registered.
        var model = new ReadModelDefinition(
            ReadModelIdentifier.NotSet,
            ReadModelContainerName.NotSet,
            ReadModelDisplayName.NotSet,
            ReadModelOwner.None,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);

        var messagesSubscription = messages.Subscribe(message =>
        {
            switch (message.Content.Value)
            {
                case RegisterReducer register:
                    handshake.Receive();
                    if (SystemStoreGuard.RegistrationRefusal(new(register.EventStore, register.Namespace, register.Reducer.ReducerId, register.Reducer.EventSequenceId, register.Reducer.ReadModel, register.ConnectionId)) is { } refusal)
                    {
                        handshake.FailVerification(refusal, KernelRegistrationOutcome.Refused);

                        break;
                    }

                    _ = VerifyRegistration(register);
                    break;

                case ReducerResult result:
                    foreach (var (partition, subscriberResult) in ToSubscriberResults(result, model))
                    {
                        RememberReturnedState(stateFingerprints, partition, subscriberResult);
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
        IObserver<ReduceOperationMessage>? observableObserver = null;
        var revoked = false;
        (ReducerEventsObserver? deliver, ReducerReplayObserver? replay) = (null, null);
        ReducerPageObserver? deliverPage = null;

        var observable = Observable.Create<ReduceOperationMessage>(
            async (observer, cancellationToken) =>
            {
                observableObserver = observer;
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, context.CancellationToken);
                try
                {
                    var registration = await handshake.Task.WaitAsync(cancellation.Token);
                    registration.Namespace = (await namespaceCasing.Canonicalize(registration.EventStore, registration.Namespace)).Value;
                    connectionId = registration.ConnectionId;
                    observerId = registration.Reducer.ReducerId;
                    eventStoreName = registration.EventStore;
                    namespaceName = registration.Namespace;

                    var reducerDefinition = registration.Reducer.ToChronicle() with { PageDelivery = registration.PageDelivery.ToChronicle() };
                    using (var gate = await handshake.Admit(registrationGate, cancellation.Token))
                    {
                        try
                        {
                            using var validating = handshake.EnterPhase(RegistrationTelemetry.PhaseName.Validating);
                            model = await grainFactory.GetReadModel(registration.Reducer.ReadModel, registration.EventStore).GetDefinition();
                            ValidateReadModelDefinition(registration, model);
                            await provenance.EnsureReadable(registration.EventStore, registration.Namespace, model);
                        }
                        catch (Exception exception)
                        {
                            throw CreateRegistrationFailure(registration, exception);
                        }

                        logger.Subscribing(
                            registration.Reducer.ReducerId,
                            registration.EventStore,
                            registration.Namespace,
                            registration.Reducer.EventSequenceId,
                            registration.ConnectionId);

                        var key = new ConnectedObserverKey(
                            registration.Reducer.ReducerId,
                            registration.EventStore,
                            registration.Namespace,
                            registration.Reducer.EventSequenceId,
                            registration.ConnectionId);

                        var deliversPages = registration.PageDelivery?.Enabled == true;

                        // The state of the next reduce is about as large as that of the last, which sizes its buffer in one go.
                        var lastInitialStateSize = 0;
                        ReducerPartition ToPartition(ReduceOperation reduceOperation)
                        {
                            var partition = reduceOperation.Partition.Value.ToString()!;

                            // A state the client already holds is not serialized at all: the client returned it on its previous reduce.
                            var initialStateUnchanged = IsInitialStateUnchanged(stateFingerprints, partition, reduceOperation.InitialState);

                            // Compact JSON: JsonNode.ToString() writes indented JSON, which inflates every reduce's state by the whitespace.
                            var initialState = reduceOperation.InitialState is null || initialStateUnchanged ? null : SerializeInitialState(reduceOperation.InitialState, model.GetSchemaForLatestGeneration(), lastInitialStateSize);
                            lastInitialStateSize = initialState?.Length ?? lastInitialStateSize;
                            if (initialState?.Length > LargeStateWarningThreshold)
                            {
                                logger.LargeInitialState(observerId, partition, initialState.Length);
                            }

                            return new ReducerPartition
                            {
                                Partition = partition,
                                InitialState = initialState,
                                InitialStateUnchanged = initialStateUnchanged,
                                Events = reduceOperation.Events.Select(_ => _.ToContract(jsonSerializerOptions)).ToArray()
                            };
                        }

                        deliver = (reduceOperation, tcs) =>
                        {
                            var deliveryId = pendingDeliveries.Add(reduceOperation.Partition, tcs);
                            var reducerPartition = ToPartition(reduceOperation);
                            var message = CreateDelivery(deliveryId, reduceOperation);

                            if (deliversPages)
                            {
                                message.Partitions = [reducerPartition];
                            }
                            else
                            {
                                message.Partition = reducerPartition.Partition;
                                message.InitialState = reducerPartition.InitialState;
                                message.InitialStateUnchanged = reducerPartition.InitialStateUnchanged;
                                message.Events = reducerPartition.Events;
                            }

                            observer.OnNext(message);
                        };
                        if (deliversPages)
                        {
                            deliverPage = (operations, completions) =>
                            {
                                var deliveryId = pendingDeliveries.AddPage(completions.ToDictionary(_ => (Concepts.Events.EventSourceId)_.Key, _ => _.Value));
                                var message = CreateDelivery(deliveryId, operations[0]);
                                message.Partitions = [.. operations.Select(ToPartition)];
                                observer.OnNext(message);
                            };
                        }

                        replay = (replayState, partition) =>
                        {
                            ForgetState(stateFingerprints, partition);
                            observer.OnNext(new ReduceOperationMessage { Partition = partition, ReplayState = (Contracts.Observation.ReplayState)replayState });
                        };

                        reducerMediator.Subscribe(
                            registration.Reducer.ReducerId,
                            registration.ConnectionId,
                            registration.EventStore,
                            registration.Namespace,
                            deliver);

                        if (deliverPage is not null)
                        {
                            reducerMediator.SubscribePages(
                                registration.Reducer.ReducerId,
                                registration.ConnectionId,
                                registration.EventStore,
                                registration.Namespace,
                                deliverPage,
                                registration.PageDelivery.ToChronicle());
                        }

                        reducerMediator.SubscribeReplayNotifications(
                            registration.Reducer.ReducerId,
                            registration.ConnectionId,
                            registration.EventStore,
                            registration.Namespace,
                            replay);

                        // The parent is the long-lived Observe request, which the server deliberately does not trace.
                        var requestActivity = Activity.Current;
                        Activity.Current = null;
                        try
                        {
                            using var span = activitySource.Register();
                            span?.Activity?.Tag(key, ObserverType.Reducer);

                            clientObserver = clientReducerSubscriptions.Create(key);
                            var reducer = clientObserver;
                            using var subscribing = handshake.EnterPhase(RegistrationTelemetry.PhaseName.Subscribing);
                            await ObserverRegistrationEstablishment.Establish(
                                () => reducer.SetDefinitionAndSubscribe(reducerDefinition),
                                (attempt, _) => logger.SubscribingTimedOut(registration.Reducer.ReducerId, registration.ConnectionId, attempt),
                                () => gate.Reenter(cancellation.Token),
                                cancellation.Token);
                        }
                        catch (Exception exception)
                        {
                            throw CreateRegistrationFailure(registration, exception);
                        }
                        finally
                        {
                            Activity.Current = requestActivity;
                        }
                    }

                    handshake.Complete(KernelRegistrationOutcome.Applied);
                    var observerGrain = grainFactory.GetGrain<IObserver>(new ObserverKey(registration.Reducer.ReducerId, registration.EventStore, registration.Namespace, registration.Reducer.EventSequenceId));
                    await ClientSubscriptionKeeper.KeepWhileConnected(
                        () => reducerDefinition.IsActive
                            ? ClientSubscriptionKeeper.KeepSubscription(
                                ClientSubscriptionKeeper.ConfirmFromDurableSubscription(
                                    ClientSubscriptionKeeper.ConfirmFromObserver(clientObserver!.IsSubscriptionIntact, observerGrain, registration.ConnectionId),
                                    dormantObservers,
                                    new ConnectedObserverKey(registration.Reducer.ReducerId, registration.EventStore, registration.Namespace, registration.Reducer.EventSequenceId, registration.ConnectionId)),
                                () => clientObserver.KeepSubscription(reducerDefinition))
                            : KeepInactive(clientObserver!, reducerDefinition),
                        SubscriptionCheckSchedule.From(options.Value),
                        siloSupervisor,
                        registration.ConnectionId,
                        logger,
                        cancellation.Token);

                    logger.Disconnected(
                        registration.Reducer.ReducerId,
                        registration.EventStore,
                        registration.Namespace,
                        registration.Reducer.EventSequenceId,
                        registration.ConnectionId);
                }
                catch (OperationCanceledException)
                {
                    handshake.Complete(KernelRegistrationOutcome.Cancelled);
                    clientObserver = ObserverAfterCancellation(clientObserver, revoked, (observerId, connectionId));
                }
                catch (Exception ex)
                {
                    handshake.RecordStreamFailure(ex);
                    logger.Disengage(observerId, connectionId, ex);
                    context.RecordFailure(ex);
                    observer.OnError(ex);
                }
                finally
                {
                    messagesSubscription.Dispose();
                    var ownsRegistration = DisconnectStream((observerId, connectionId, eventStoreName, namespaceName), deliver, replay);
                    pendingDeliveries.Disconnect(new(ObserverSubscriberResult.Disconnected(), new ExpandoObject()));
                    await ReleaseRegistration(clientObserver, observerId, connectionId, ownsRegistration);
                    clientObserver = null;
                }
            });

        CancellationTokenRegistration? register = null;

        register = context.CancellationToken.Register(() =>
        {
            handshake.Complete(KernelRegistrationOutcome.Cancelled);
            logger.ObserverStreamDisconnected(observerId, connectionId);
            stateFingerprints.Clear();
            pendingDeliveries.Disconnect(new(ObserverSubscriberResult.Disconnected(), new ExpandoObject()));
            observableObserver?.OnCompleted();
            DisconnectStream((observerId, connectionId, eventStoreName, namespaceName), deliver, replay);

            register?.Dispose();
        });

        return MonitorRegistration(observable, handshake, context, (messagesSubscription, register, () => revoked = true));

        async Task VerifyRegistration(RegisterReducer registration)
        {
            try
            {
                var verification = connectionOwnership.Verify(grainFactory, reservationVerifier, registration.ConnectionId, caller.Owner, options.Value.Clustering.ResponseTimeout, cancellationToken: context.CancellationToken);
#pragma warning disable MA0042 // Result is read only after successful synchronous completion; the hot path must not block or allocate.
                var access = verification.IsCompletedSuccessfully ? verification.Result : await verification;
#pragma warning restore MA0042
                if (access == ConnectionAccessOutcome.Unverifiable)
                {
                    logger.ConnectionOwnershipUnverifiable(registration.ConnectionId);
                    handshake.FailVerification(new RpcException(new Status(StatusCode.Unavailable, "The connection could not be verified.")), KernelRegistrationOutcome.Failed);

                    return;
                }
                if (access == ConnectionAccessOutcome.Denied)
                {
                    logger.ConnectionNotAvailableToCaller(registration.ConnectionId, registration.EventStore, registration.Namespace);
                    handshake.FailVerification(new RpcException(new Status(StatusCode.PermissionDenied, "The connection is not available to the caller.")), KernelRegistrationOutcome.Refused);

                    return;
                }

                logger.Registering(registration.Reducer.ReducerId, registration.EventStore, registration.Namespace, registration.Reducer.EventSequenceId, registration.ConnectionId);
                stateFingerprints.Enabled = registration.StateCaching?.Enabled == true;
                await SystemStoreGuard.CompleteRegistration(context, registration.EventStore, registration.Namespace, StoreAccess.Read | StoreAccess.Manage, handshake.Source, registration);
                handshake.RecordGuardFailure();
            }
            catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
            {
                handshake.CancelVerification(context.CancellationToken);
            }
            catch (Exception exception)
            {
                handshake.FailVerification(exception, KernelRegistrationOutcome.Failed);
            }
        }
    }

    /// <summary>
    /// Keeps an inactive reducer: there is no subscription to lose, only a registration a webhook may still hold back.
    /// </summary>
    /// <param name="reducer">The client <see cref="IClientReducerSubscription"/>.</param>
    /// <param name="definition">The definition the client registered.</param>
    /// <returns>
    /// False while the registration is still deferred, so the keeper tries to complete it every revise interval; true once
    /// it is complete, so the keeper checks it at the safety-net interval.
    /// </returns>
    /// <remarks>
    /// A failing check counts as deferred, so the keeper tries to complete the registration again.
    /// </remarks>
    internal static async Task<bool> KeepInactive(IClientReducerSubscription reducer, Concepts.Observation.Reducers.ReducerDefinition definition)
    {
        await reducer.KeepSubscription(definition);
        try
        {
            return !await reducer.IsRegistrationDeferred();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// Validates that the read model a reducer registers for is known to the kernel and has a usable key.
    /// </summary>
    /// <param name="registration">The reducer registration.</param>
    /// <param name="readModel">The definition the kernel holds for the read model, if any.</param>
    /// <exception cref="ReducerRegistrationFailed">The read model is not registered or its definition is invalid.</exception>
    internal static void ValidateReadModelDefinition(RegisterReducer registration, ReadModelDefinition? readModel)
    {
        // An unknown read model comes back from its grain as an empty state: no definition, or one without sink or schemas.
        if (readModel?.Sink is null || readModel.Schemas is null)
        {
            throw CreateRegistrationFailure(registration, new ReadModelNotRegisteredForReducer(registration.Reducer.ReadModel));
        }

        var schema = readModel.GetSchemaForLatestGeneration();

        if (schema.HasKeyProperty())
        {
            var keyPropertyName = schema.GetKeyProperty().Name;
            var keyPropertyPath = new PropertyPath(keyPropertyName);
            if (schema.GetSchemaPropertyForPropertyPath(keyPropertyPath) is null)
            {
                throw CreateRegistrationFailure(
                    registration,
                    new InvalidReadModelDefinitionForReducer(readModel.Identifier, $"The key property path '{keyPropertyPath.Path}' does not exist in the read model schema."));
            }

            return;
        }

        // When no explicit key property is declared, validate that there are properties at all
        // so that the key can be inferred. The MongoDBConverter handles the case where the
        // heuristic key name doesn't exist in the schema gracefully.
        var likelyKeyPropertyName = schema.GetLikelyKeyPropertyName();
        if (string.IsNullOrWhiteSpace(likelyKeyPropertyName))
        {
            throw CreateRegistrationFailure(
                registration,
                new InvalidReadModelDefinitionForReducer(readModel.Identifier, "No key property could be inferred from the read model schema."));
        }
    }

    static ReduceOperationMessage CreateDelivery(ulong deliveryId, ReduceOperation operation) => new()
    {
        DeliveryId = deliveryId,
        DeliverWithinMilliseconds = DeliveryDeadlines.ToMilliseconds(operation.DeliverWithin),
        Origin = operation.Origin.ToContract(),
        TraceParent = operation.TraceParent
    };

    static bool IsInitialStateUnchanged(ReducerStateFingerprints stateFingerprints, string partition, ExpandoObject? initialState)
    {
        if (!stateFingerprints.Enabled || initialState is null || !stateFingerprints.Has(partition))
        {
            return false;
        }

        return ReadModelStateFingerprint.TryCompute(initialState, out var fingerprint) && stateFingerprints.IsUnchanged(partition, fingerprint);
    }

    static void RememberReturnedState(ReducerStateFingerprints stateFingerprints, string partition, ReducerSubscriberResult result)
    {
        if (!stateFingerprints.Enabled)
        {
            return;
        }

        // Only a handled partition with a state is remembered; anything else makes the next delivery carry the full state.
        if (result.ObserverResult.State == ObserverSubscriberState.Ok &&
            result.ReadModelState is not null &&
            ReadModelStateFingerprint.TryCompute(result.ReadModelState, out var fingerprint))
        {
            stateFingerprints.Set(partition, fingerprint);
            return;
        }

        stateFingerprints.Remove(partition);
    }

    static void ForgetState(ReducerStateFingerprints stateFingerprints, string? partition)
    {
        if (string.IsNullOrEmpty(partition))
        {
            stateFingerprints.Clear();
            return;
        }

        stateFingerprints.Remove(partition);
    }

    static IObservable<ReduceOperationMessage> MonitorRegistration(IObservable<ReduceOperationMessage> source, ObserverRegistrationHandshake<RegisterReducer> handshake, CallContext context, (IDisposable Messages, CancellationTokenRegistration? Registration, Action Refused) ownership) =>
        Observable.FromAsync(() => handshake.Task.WaitAsync(context.CancellationToken))
            .Catch<RegisterReducer, OperationCanceledException>(_ => Observable.Empty<RegisterReducer>())
            .SelectMany(arguments => StoreCapabilityGuard.EndWhenRevoked(source, context, arguments.EventStore, arguments.Namespace, StoreAccess.Read | StoreAccess.Manage))
            .Do(_ => { }, _ => ownership.Refused())
            .Finally(() =>
            {
                handshake.RecordStreamDisposal();
                ownership.Messages.Dispose();
                ownership.Registration?.Dispose();
            });

    static ReducerRegistrationFailed CreateRegistrationFailure(RegisterReducer registration, Exception exception)
    {
        if (exception is ReducerRegistrationFailed reducerRegistrationFailed)
        {
            return reducerRegistrationFailed;
        }

        var rootCause = exception is AggregateException aggregateException ? aggregateException.Flatten().InnerExceptions.FirstOrDefault() ?? exception : exception;
        return new ReducerRegistrationFailed(
            registration.Reducer.ReducerId,
            registration.EventStore,
            registration.Namespace,
            registration.Reducer.EventSequenceId,
            registration.ConnectionId,
            rootCause);
    }

    IClientReducerSubscription? ObserverAfterCancellation(IClientReducerSubscription? observer, bool revoked, (ObserverId Observer, ConnectionId Connection) stream)
    {
        logger.DisconnectedUngracefully(stream.Observer, stream.Connection);
        return revoked ? observer : null;
    }

    bool DisconnectStream(
        (ObserverId ObserverId, ConnectionId ConnectionId, EventStoreName EventStore, EventStoreNamespaceName Namespace) key,
        ReducerEventsObserver? deliver,
        ReducerReplayObserver? replay) =>
        deliver is null || replay is null || reducerMediator.Disconnected(key.ObserverId, key.ConnectionId, key.EventStore, key.Namespace, deliver, replay);

    async Task ReleaseRegistration(IClientReducerSubscription? clientObserver, ObserverId observerId, ConnectionId connectionId, bool ownsRegistration)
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

    IEnumerable<(string Partition, ReducerSubscriberResult Result)> ToSubscriberResults(ReducerResult result, ReadModelDefinition model) =>
        result.Partitions.Count > 0
            ? result.Partitions.Select(_ => (_.Partition, ToSubscriberResult(result.DeliveryId, _.Partition, () => new ReducerSubscriberResult(_.ToObserverSubscriberResult(TimeProvider.System), ToReadModelState(_.ReadModelState, model)))))
            : [(result.Partition, ToSubscriberResult(result.DeliveryId, result.Partition, () => new ReducerSubscriberResult(
                ObservationResultConverters.ToObserverSubscriberResult(result.State, result.LastSuccessfulObservation, result.ExceptionMessages, result.ExceptionStackTrace, result.RetryAfterMilliseconds, TimeProvider.System),
                ToReadModelState(result.ReadModelState, model))))];

    /// <summary>
    /// Converts a result of the client, failing the delivery when the state it returned cannot be read.
    /// </summary>
    /// <remarks>
    /// Reading the state can fail - on a state too large to materialize it fails with an out of memory. That must
    /// fail the delivery: an exception here would leave the observer waiting for an answer that has already
    /// arrived, until the subscriber timeout, which is minutes.
    /// </remarks>
    /// <param name="deliveryId">The identifier of the delivery.</param>
    /// <param name="partition">The partition the result is for.</param>
    /// <param name="convert">Converts the result.</param>
    /// <returns>The <see cref="ReducerSubscriberResult"/>.</returns>
    ReducerSubscriberResult ToSubscriberResult(ulong deliveryId, string partition, Func<ReducerSubscriberResult> convert)
    {
        try
        {
            return convert();
        }
        catch (Exception exception)
        {
            logger.UnreadableDeliveryResult(deliveryId, partition, exception);
            return new ReducerSubscriberResult(ObserverSubscriberResult.Failed(Concepts.Events.EventSequenceNumber.Unavailable, exception.Message), null);
        }
    }

    ExpandoObject? ToReadModelState(string? readModelState, ReadModelDefinition model) =>
        readModelState is null ? null : expandoObjectConverter.ToExpandoObject(LargeJson.ToUtf8(readModelState), model.GetSchemaForLatestGeneration());

    string SerializeInitialState(ExpandoObject state, JsonSchema schema, int sizeHint)
    {
        var normalized = ReleasedClientValues.Normalize(state, schema);
        if (ReferenceEquals(normalized, state))
        {
            if (!ReleasedClientValues.HasReadModelDates(schema))
            {
                return LargeJson.Serialize(writer => expandoObjectConverter.WriteJson(writer, state, schema), jsonSerializerOptions, sizeHint);
            }

            if (expandoObjectConverter is ExpandoObjectConverter streamingConverter)
            {
                return LargeJson.Serialize(writer => streamingConverter.WriteJson(writer, state, schema, shortReadModelDates: true), jsonSerializerOptions, sizeHint);
            }
        }

        // Preserve the exact placeholder, including explicit nulls for formatted reference types.
        var json = ReleasedClientValues.NormalizeReadModel(expandoObjectConverter.ToJsonObject(state, schema), schema);
        return LargeJson.Serialize(json, jsonSerializerOptions, sizeHint);
    }
}
