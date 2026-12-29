// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.Core;
using Orleans.TestKit;
using Orleans.Utilities;
using IChronicleStorage = Cratis.Chronicle.Storage.IStorage;
using IEventStoreNamespaceStorage = Cratis.Chronicle.Storage.IEventStoreNamespaceStorage;
using IEventStoreStorage = Cratis.Chronicle.Storage.IEventStoreStorage;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.given;

public class a_catch_up_observer_job : Specification
{
    protected TestKitSilo _silo = new();
    protected TestableCatchUpObserver _job;
    protected IObserver _observer;
    protected IObserverServiceClient _catchupServiceClient;
    protected IChronicleStorage _storage;
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected EventSequenceNumber _lastEvent = 1000UL;
    protected IJobStorage _jobStorage;
    protected IJobStepStorage _jobStepStorage;
    protected IJobTypes _jobTypes;
    protected IObserverKeyIndexes _keyIndexes;
    protected IObserverKeyIndex _keyIndex;
    protected JobId _jobId;
    protected JobKey _jobKey;
    protected CatchUpObserverRequest _request;
    protected IStorage<JobStateWithLastHandledEvent> _stateStorage;

    protected static IObserverKeys CreateKeys(params Key[] keys) => new TestObserverKeys(keys);

    /// <summary>
    /// Start the job and let it get as far as preparing and starting its steps. Catch-up hands that work to its own
    /// next turn rather than doing it inside <c language="csharp">Start</c>, so a spec about the steps has to fire the timer that
    /// carries it.
    /// </summary>
    /// <returns>The task representing the operation.</returns>
    protected async Task StartAndLetTheStepsCome()
    {
        await _job.Start(_request);
        await _silo.TimerRegistry.FireAllAsync();
    }

    async Task Establish()
    {
        _jobId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        _jobKey = new("event-store", "namespace");

        var observerKey = new ObserverKey("observer-id", "event-store", "namespace", EventSequenceId.Log);
        _request = new(
            observerKey,
            ObserverType.Projection,
            EventSequenceNumber.First,
            []);

        _catchupServiceClient = Substitute.For<IObserverServiceClient>();
        _storage = Substitute.For<IChronicleStorage>();
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _jobStorage = Substitute.For<IJobStorage>();
        _jobStepStorage = Substitute.For<IJobStepStorage>();
        _jobTypes = Substitute.For<IJobTypes>();
        _keyIndexes = Substitute.For<IObserverKeyIndexes>();
        _keyIndex = Substitute.For<IObserverKeyIndex>();

        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStoreStorage);
        _eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_namespaceStorage);
        _eventStoreStorage.Observers.Get(Arg.Any<ObserverId>()).Returns(ObserverDefinition.Empty);
        _namespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>(), Arg.Any<EventSourceType>(), Arg.Any<EventStreamId>(), Arg.Any<EventStreamType>())
            .Returns(_ => Task.FromResult(_lastEvent));
        _namespaceStorage.Jobs.Returns(_jobStorage);
        _namespaceStorage.JobSteps.Returns(_jobStepStorage);
        _namespaceStorage.ObserverKeyIndexes.Returns(_keyIndexes);

        _keyIndexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(Task.FromResult(_keyIndex));
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys());

        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>())
            .Returns(Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));

        _jobTypes.GetFor(Arg.Any<Type>())
            .Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("CatchUpObserver")));

        _silo.AddService(new JsonSerializerOptions());
        _silo.AddService(_catchupServiceClient);
        _silo.AddService(_storage);
        _silo.AddService(_jobTypes);
        _silo.AddService(NullLogger<IJob>.Instance);
        _silo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);

        var loggerFactory = Substitute.For<ILoggerFactory>();
        _silo.AddService(loggerFactory);
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(NullLogger.Instance);

        _observer = Substitute.For<IObserver>();
        _observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed);
        _observer.RegisterCatchingUpPartitions(Arg.Any<JobId>(), Arg.Any<ulong?>(), Arg.Any<IEnumerable<Key>>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(true);
        _observer.GetFailedPartitionKeys().Returns(Task.FromResult(Enumerable.Empty<Key>()));
        _silo.AddProbe(_ => _observer);

        _stateStorage = _silo.StorageManager.GetStorage<JobStateWithLastHandledEvent>(
            typeof(TestableCatchUpObserver).FullName);

        _job = await _silo.CreateGrainAsync<TestableCatchUpObserver>(_jobId, _jobKey);
    }
}
