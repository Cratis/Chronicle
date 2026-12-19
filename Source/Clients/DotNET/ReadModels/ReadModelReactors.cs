// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reflection;
using System.Text.Json;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelReactors"/>.
/// </summary>
/// <param name="eventStore">The <see cref="IEventStore"/> the reactors belong to.</param>
/// <param name="clientArtifactsProvider">The <see cref="IClientArtifactsProvider"/> used to discover reactors.</param>
/// <param name="artifactActivator">The <see cref="IClientArtifactsActivator"/> used to activate reactor instances.</param>
/// <param name="serviceProvider">The <see cref="IServiceProvider"/> used to create dependency-resolution scopes.</param>
/// <param name="invoker">The <see cref="IReadModelReactorInvoker"/> used to invoke handler methods.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> used when diffing materialized instances.</param>
/// <param name="logger">The <see cref="ILogger{T}"/> for logging.</param>
public class ReadModelReactors(
    IEventStore eventStore,
    IClientArtifactsProvider clientArtifactsProvider,
    IClientArtifactsActivator artifactActivator,
    IServiceProvider serviceProvider,
    IReadModelReactorInvoker invoker,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<ReadModelReactors> logger) : IReadModelReactors
{
    readonly object _sync = new();
    readonly List<IDisposable> _subscriptions = [];
    bool _released;
    int _generation;
    Type[]? _reactorTypes;

    /// <summary>
    /// Gets the dispatch limits configured for the event store.
    /// </summary>
    internal ReadModelReactorOptions Options { get; init; } = new();

    /// <summary>
    /// Gets the <see cref="System.TimeProvider"/> measuring how long a producer waits for room in the pending queue.
    /// </summary>
    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <inheritdoc/>
    public void Start()
    {
        var reactorTypes = clientArtifactsProvider.ReadModelReactors.ToArray();
        int generation;
        List<IDisposable> previous;
        ReadModelReactorDispatcher dispatcher;
        lock (_sync)
        {
            if (_released || _reactorTypes?.SequenceEqual(reactorTypes) == true)
            {
                return;
            }

            _reactorTypes = reactorTypes;
            generation = ++_generation;
            previous = _subscriptions.ToList();
            _subscriptions.Clear();
            dispatcher = new(Options.MaxConcurrency, Options.MaxPendingInvocations, Options.PendingInvocationsWaitTimeout, logger, TimeProvider);

            // Stop the dispatcher before disposing subscriptions, including during synchronous subscription setup.
            _subscriptions.Add(dispatcher);
        }

        // Registration can discover a new reactor catalog after reconnecting.
        DisposeAll(previous);

        // Subscribing reaches into the services, so it never runs under the lock.
        var started = new List<IDisposable>();
        try
        {
            foreach (var reactorType in reactorTypes)
            {
                foreach (var readModelType in ReadModelReactorMethods.GetReadModelTypesFor(reactorType))
                {
                    SubscribeFor(reactorType, readModelType, started, dispatcher);
                }
            }
        }
        finally
        {
            Publish(started, generation);
        }
    }

    /// <inheritdoc/>
    public void Stop() => Dispose();

    /// <inheritdoc/>
    public void Dispose()
    {
        DisposeAll(TakeSubscriptions(release: false));
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the reactors of an event store whose creation failed and that no caller holds. Closes the
    /// subscriptions and makes a <see cref="Start"/> that is still in flight a no-op.
    /// </summary>
    internal void Release() => DisposeAll(TakeSubscriptions(release: true));

    static void DisposeAll(List<IDisposable> subscriptions)
    {
        foreach (var subscription in subscriptions)
        {
            subscription.Dispose();
        }
    }

    List<IDisposable> TakeSubscriptions(bool release)
    {
        lock (_sync)
        {
            _released |= release;
            _reactorTypes = null;
            _generation++;
            var taken = _subscriptions.ToList();
            _subscriptions.Clear();
            return taken;
        }
    }

    void Publish(List<IDisposable> started, int generation)
    {
        lock (_sync)
        {
            if (!_released && generation == _generation)
            {
                _subscriptions.AddRange(started);
                return;
            }
        }

        DisposeAll(started);
    }

    void SubscribeFor(Type reactorType, Type readModelType, List<IDisposable> subscriptions, ReadModelReactorDispatcher dispatcher)
    {
        var subscribe = typeof(ReadModelReactors)
            .GetMethod(nameof(Subscribe), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(readModelType);
        subscribe.Invoke(this, [reactorType, subscriptions, dispatcher]);
    }

    void Subscribe<TReadModel>(Type reactorType, List<IDisposable> subscriptions, ReadModelReactorDispatcher dispatcher)
    {
        if (Attribute.IsDefined(reactorType, typeof(MaterializedAttribute)))
        {
            subscriptions.Add(SubscribeMaterialized<TReadModel>(reactorType, dispatcher));
            return;
        }

        // Admit all methods of one change in order, even if queue pressure pauses this notification.
        var subscription = eventStore.ReadModels.Watch<TReadModel>().Synchronize().Subscribe(
            changeset => DispatchAll(
                dispatcher,
                new(reactorType, typeof(TReadModel), changeset.ModelKey),
                changeset.ReadModel,
                (changeset.ChangeType, changeset.ChangeContext ?? EventContext.EmptyWithEventSourceId(changeset.ModelKey))),
            error => logger.FailedDispatchingReadModelChange(reactorType.Name, error));
        subscriptions.Add(subscription);
    }

    IDisposable SubscribeMaterialized<TReadModel>(Type reactorType, ReadModelReactorDispatcher dispatcher)
    {
        var differ = new MaterializedReadModelDiffer(jsonSerializerOptions);
        return eventStore.ReadModels.Materialized.ObserveInstances<TReadModel>(take: InstanceCount.Unlimited).Synchronize().Subscribe(
            window =>
            {
                foreach (var change in differ.Diff(window.Cast<object>()))
                {
                    DispatchAll(
                        dispatcher,
                        new(reactorType, typeof(TReadModel), change.ModelKey),
                        change.Instance,
                        (change.ChangeType, EventContext.EmptyWithEventSourceId(change.ModelKey)));
                }
            },

            // Without a handler the failure would be rethrown on whichever thread delivered it.
            error => logger.FailedObservingMaterializedReadModel(typeof(TReadModel).Name, reactorType.Name, error));
    }

    void DispatchAll(
        ReadModelReactorDispatcher dispatcher,
        ReadModelReactorDispatcher.Key key,
        object? readModel,
        (ReadModelChangeType Type, EventContext Context) change)
    {
        var methods = ReadModelReactorMethods.GetFor(key.ReactorType)
            .Where(_ => _.ReadModelType == key.ReadModelType && _.ChangeType == change.Type);
        foreach (var method in methods)
        {
            dispatcher.Enqueue(key, () => Dispatch(key.ReactorType, method, readModel, change.Context));
        }
    }

    async Task Dispatch(Type reactorType, ReadModelReactorMethod method, object? readModel, EventContext changeContext)
    {
        try
        {
            using var delivery = ObserverDeliveryScope.Enter(
                serviceProvider,
                new(eventStore.Name, eventStore.Namespace, ObserverId.Unspecified, ObserverDeliveryKind.ReadModelReactor, reactorType));
            await using var scope = serviceProvider.CreateAsyncScope();
            var activated = artifactActivator.Activate(scope.ServiceProvider, reactorType);
            if (activated.TryGetException(out var activationException))
            {
                logger.FailedActivatingReadModelReactor(reactorType.Name, activationException);
                return;
            }

            await using var instance = activated.AsT0;
            await invoker.Invoke(eventStore, instance.Instance, method, readModel, changeContext, scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            logger.FailedDispatchingReadModelChange(reactorType.Name, ex);
        }
    }
}
