// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Alerts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Alerts;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Recommendations;
using Cratis.Chronicle.Supervision;
using Cratis.Metrics;
using Cratis.Monads;
using Cratis.Traces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute.Extensions;
using Orleans.Core;
using Orleans.TestKit;
using Orleans.TestKit.Storage;
using Orleans.Timers;
using AppendedEventsQueueSubscription = Cratis.Chronicle.EventSequences.AppendedEventsQueueSubscription;
using IAppendedEventsQueues = Cratis.Chronicle.EventSequences.IAppendedEventsQueues;
using IChronicleEventStoreStorage = Cratis.Chronicle.Storage.IEventStoreStorage;
using IChronicleStorage = Cratis.Chronicle.Storage.IStorage;
using IEventSequence = Cratis.Chronicle.EventSequences.IEventSequence;
using IEventStoreNamespaceStorage = Cratis.Chronicle.Storage.IEventStoreNamespaceStorage;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer : Specification
{
    protected Observer _observer;
    protected TimeProvider _timeProvider = TimeProvider.System;

    /// <summary>
    /// Gets or sets the running-state change time held by the substituted observer state storage.
    /// </summary>
    protected DateTimeOffset? _persistedRunningStateChangedAt;
    protected IObserverSubscriber _subscriber;
    protected IJobsManager _jobsManager;
    protected IObserverAlerts _observerAlerts;
    protected IObserverServiceClient _observerServiceClient;
    protected ISiloSupervisor _supervisor;
    protected FailedPartitions _failedPartitionsState;
    protected virtual ObserverId _observerId => "d2a138a2-6ca5-4bff-8a2f-ffd8534cc80e";
    protected virtual ObserverKey _observerKey => new(_observerId, EventStoreName.NotSet, EventStoreNamespaceName.NotSet, EventSequenceId.Log);
    protected TestKitSilo _silo = new();
    protected Cratis.Chronicle.Namespaces.INamespaces _namespaces = CreateExistingNamespaces();
    protected IStorage<ObserverState> _stateStorage;
    protected TestStorageStats _storageStats => _silo.StorageStats<Observer, ObserverState>()!;
    protected IStorage<ObserverDefinition> _definitionStorage;
    protected IStorage<FailedPartitions> _failedPartitionsStorage;
    protected TestStorageStats _failedPartitionsStorageStats => _silo.StorageManager.GetStorageStats(nameof(FailedPartition))!;
    protected IEventSequence _eventSequence;
    protected IAppendedEventsQueues _appendedEventsQueues;
    protected IConfigurationForObserverProvider _configurationProvider;
    protected IChronicleStorage _storage;
    protected IChronicleEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _eventStoreNamespaceStorage;
    protected IJobStorage _jobStorage;
    protected IJobStepStorage _jobStepStorage;
    protected IInFlightEventsStorage _inFlightEventsStorage;
    protected IRecommendationStorage _recommendationStorage;
    protected IObserverHandledCountsStorage _observerHandledCountsStorage;
    protected IEventTypesStorage _eventTypesStorage;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected IEventCompliance _eventCompliance;
    protected IEventGenerationRelease _eventGenerationRelease;
    protected Observers _observersConfig;
    protected IWebhookTargetPolicy _webhookTargetPolicy;
    protected ILogger<Observer> _logger;
    protected ILoggerFactory _loggerFactory;
    protected IMeter<Observer>? _meter;
    protected IClusterReleases _clusterReleases;

    protected virtual Observers CreateWebhookRetryConfig() => _observersConfig;

    protected virtual void ConfigureProbes(TestKitSilo silo)
    {
    }

    /// <summary>
    /// Gets whether every silo of the cluster runs a release that supports dormant observers. Not by default, so an observer
    /// is never released as dormant unless a specification says the cluster is ready for it.
    /// </summary>
    protected virtual bool DormantFloorIsReached => false;

    /// <summary>
    /// Gets whether the cluster is uniform at the release that persists the held-back ledger (#4583).
    /// </summary>
    protected virtual bool HeldBackFloorIsReached => false;

    protected virtual Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0 };

    /// <summary>
    /// Creates the admission of catch-up jobs. By default every observer is admitted, so the limit never gets in the way.
    /// </summary>
    /// <returns>The <see cref="ICatchUpAdmission"/> to register.</returns>
    protected virtual ICatchUpAdmission CreateCatchUpAdmission()
    {
        var admission = Substitute.For<ICatchUpAdmission>();
        admission.TryAdmit(Arg.Any<ObserverKey>(), Arg.Any<int>(), Arg.Any<ulong>()).Returns(_ => Task.FromResult<IDisposable?>(Substitute.For<IDisposable>()));
        return admission;
    }

    protected virtual IActivitySource<Observer> CreateActivitySource() => new ActivitySource<Observer>();

    void AddServices(TestKitSilo silo)
    {
        var options = Substitute.For<IOptionsMonitor<ChronicleOptions>>();
        options.CurrentValue.Returns(new ChronicleOptions { Webhooks = new() { Retry = CreateWebhookRetryConfig() } });
        silo.AddService(options);
        silo.AddService(_configurationProvider);
        silo.AddService(_storage);
        silo.AddService(_clusterReleases);
        silo.AddService(_timeProvider);
        silo.AddService(_webhookTargetPolicy);
        silo.AddService(_eventCompliance);
        silo.AddService(_eventGenerationRelease);
        silo.AddService<ISubscriptionAdmission>(new SubscriptionAdmission(1000, Environment.ProcessorCount));
        silo.AddService<IObserverSubscriberSelector>(new RoundRobinObserverSubscriberSelector());
        silo.AddService(_observerServiceClient);
        silo.AddService(_supervisor);
        silo.AddService(CreateCatchUpAdmission());
        silo.AddKeyedService(WellKnown.MeterName, CreateActivitySource());
        silo.AddService(_logger);
        silo.AddService(_loggerFactory);

        if (_meter is not null)
        {
            silo.AddKeyedService(WellKnown.MeterName, _meter);
        }

        if (CreateObserverGauges() is { } observerGauges)
        {
            silo.AddService(observerGauges);
        }

        var management = Substitute.For<IManagementGrain>();
        management.GetHosts(true).Returns(new Dictionary<SiloAddress, SiloStatus>());
        silo.AddProbe(_ => management);
        silo.AddProbe(_ => _observerAlerts);
        silo.AddProbe(_ => _subscriber);
        silo.AddProbe(_ => _jobsManager);
        silo.AddProbe(_ => _appendedEventsQueues);
        silo.AddProbe(_ => _eventSequence);
        silo.AddProbe(_ => _namespaces);
        ConfigureProbes(silo);
    }

    /// <summary>
    /// Creates the meter the observer records its metrics on. By default there is none, so the observer records nothing.
    /// </summary>
    /// <returns>The <see cref="IMeter{T}"/> to register, or null for none.</returns>
    protected virtual IMeter<Observer>? CreateMeter() => null;

    /// <summary>
    /// Creates the gauges the observer reports its current state to. By default there are none.
    /// </summary>
    /// <returns>The <see cref="IObserverGauges"/> to register, or null for none.</returns>
    protected virtual IObserverGauges? CreateObserverGauges() => null;

    /// <summary>
    /// Creates the logger the observer logs to. By default it is a logger that discards everything.
    /// </summary>
    /// <returns>The <see cref="ILogger{TCategoryName}"/> to register.</returns>
    protected virtual ILogger<Observer> CreateLogger() => NullLogger<Observer>.Instance;

    static IEventTypesStorage EventTypesWithCachedDefinitions()
    {
        var storage = Substitute.For<IEventTypesStorage>();
        storage.GetDefinition(Arg.Any<EventTypeId>()).Returns(call => new EventTypeDefinition(call.Arg<EventTypeId>(), EventTypeOwner.None, false, [], []));
        return storage;
    }

    ClusterReleaseSummary ClusterSummary()
    {
        if (HeldBackFloorIsReached) return new ClusterReleaseSummary([(ClusterReleaseBoundary.HeldBackDeliveries, 1)], 0, 0);
        if (DormantFloorIsReached) return new ClusterReleaseSummary([(new SemanticVersion(19, 173, 0), 1)], 0, 0);
        return new ClusterReleaseSummary([(new SemanticVersion(19, 172, 0), 1), (new SemanticVersion(19, 173, 0), 1)], 0, 0);
    }

    async Task Establish()
    {
        _observersConfig = CreateObserversConfig();
        _clusterReleases = Substitute.For<IClusterReleases>();
        _clusterReleases.Summarize().Returns(ClusterSummary());
        _configurationProvider = Substitute.For<IConfigurationForObserverProvider>();
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(_observersConfig);
        _subscriber = Substitute.For<IObserverSubscriber>();
        _jobsManager = Substitute.For<IJobsManager>();
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _observerAlerts = Substitute.For<IObserverAlerts>();
        ApplyAlertReports();
        _eventSequence = Substitute.For<IEventSequence>();

        // A subscribed observer is on its queue - the queue only drops it behind the observer's back when it spills
        // to catch-up under back-pressure, which the specs that care about set up explicitly.
        _appendedEventsQueues = Substitute.For<IAppendedEventsQueues>();
        _appendedEventsQueues
            .Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(callInfo => new AppendedEventsQueueSubscription(callInfo.Arg<ObserverKey>(), 0));
        _appendedEventsQueues.IsSubscribed(Arg.Any<ObserverKey>()).Returns(true);

        _webhookTargetPolicy = Substitute.For<IWebhookTargetPolicy>();
        _webhookTargetPolicy.EvaluateForDelivery(Arg.Any<string>(), Arg.Any<EventStoreName?>(), Arg.Any<CancellationToken>()).Returns(WebhookTargetValidation.Allowed);
        _storage = Substitute.For<IChronicleStorage>();
        _eventStoreStorage = Substitute.For<IChronicleEventStoreStorage>();
        _eventStoreStorage.Webhooks.Has(Arg.Any<WebhookId>()).Returns(true);
        _eventStoreStorage.Webhooks.Get(Arg.Any<WebhookId>()).Returns(new WebhookDefinition(
            (WebhookId)_observerId.Value,
            WebhookOwner.Kernel,
            EventSequenceId.Log,
            [],
            new("https://receiver.example/hook", WebhookAuthorization.None, new Dictionary<string, string>())));
        _eventStoreNamespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _inFlightEventsStorage = Substitute.For<IInFlightEventsStorage>();
        _observerHandledCountsStorage = Substitute.For<IObserverHandledCountsStorage>();
        _eventTypesStorage = EventTypesWithCachedDefinitions();
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _eventCompliance = Substitute.For<IEventCompliance>();
        _eventGenerationRelease = Substitute.For<IEventGenerationRelease>();

        // Wire the storage chain: IStorage → IEventStoreStorage → IEventTypesStorage and IEventStoreNamespaceStorage → IInFlightEventsStorage / IObserverHandledCountsStorage
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStoreStorage);
        _eventStoreStorage.EventTypes.Returns(_eventTypesStorage);
        _eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_eventStoreNamespaceStorage);
        _recommendationStorage = Substitute.For<IRecommendationStorage>();
        _eventStoreNamespaceStorage.Recommendations.Returns(_recommendationStorage);
        _recommendationStorage.GetAll().Returns(ImmutableList<RecommendationState>.Empty);
        _eventStoreNamespaceStorage.InFlightEvents.Returns(_inFlightEventsStorage);
        _inFlightEventsStorage.GetFor(Arg.Any<ObserverId>()).Returns([]);
        _eventStoreNamespaceStorage.ObserverHandledCounts.Returns(_observerHandledCountsStorage);
        _eventStoreNamespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_eventSequenceStorage);

        // By default, every job looked up individually is still running - so nothing it concluded is forgotten.
        _jobStorage = Substitute.For<IJobStorage>();
        _eventStoreNamespaceStorage.Jobs.Returns(_jobStorage);
        _jobStepStorage = Substitute.For<IJobStepStorage>();
        _eventStoreNamespaceStorage.JobSteps.Returns(_jobStepStorage);
        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>()).Returns(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty));
        ConfigureDefaultJobStorage();
        _observerHandledCountsStorage.GetFor(Arg.Any<ObserverId>(), Arg.Any<Key>()).Returns(new Dictionary<EventTypeId, EventCount>());

        // By default, no schemas are known — events pass through unchanged.
        _eventTypesStorage.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns([]);

        // By default, the compliance helper passes events through unchanged.
        _eventCompliance
            .Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(callInfo => Task.FromResult(callInfo.Arg<IEnumerable<AppendedEvent>>().ToArray()));

        // Delivery outside the kernel releases like any other delivery unless a spec says otherwise.
        _eventCompliance
            .ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => _eventCompliance.Release(call.Arg<IEnumerable<AppendedEvent>>(), call.Arg<IDictionary<EventType, EventTypeSchema>>()));
        _eventGenerationRelease
            .ReleaseForDelivery(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => _eventGenerationRelease.Release(call.Arg<EventStoreName>(), call.Arg<IEnumerable<EventType>>(), call.Arg<IDictionary<EventType, EventTypeSchema>>(), call.Arg<IEnumerable<AppendedEvent>>()));

        _failedPartitionsState = Substitute.For<FailedPartitions>();

        _observerServiceClient = Substitute.For<IObserverServiceClient>();
        _supervisor = Substitute.For<ISiloSupervisor>();

        _logger = CreateLogger();
        _loggerFactory = Substitute.For<ILoggerFactory>();
        _loggerFactory.CreateLogger(Arg.Any<string>()).Returns(_logger);

        _meter = CreateMeter();
        AddServices(_silo);

        _stateStorage = _silo.StorageManager.GetStorage<ObserverState>(typeof(Observer).FullName);
        _definitionStorage = _silo.StorageManager.GetStorage<ObserverDefinition>(nameof(ObserverDefinition));
        _definitionStorage.State = new ObserverDefinition
        {
            Identifier = _observerId,
            IsReplayable = true,
        };
        await _definitionStorage.WriteStateAsync();

        _failedPartitionsStorage = _silo.StorageManager.GetStorage<FailedPartitions>(nameof(FailedPartition));
        _failedPartitionsStorage.State = _failedPartitionsState;
        _eventStoreNamespaceStorage.Observers.Get(_observerId).Returns(_ => _stateStorage.State with { Identifier = _observerId });
        _eventStoreNamespaceStorage.Observers.GetVersioned(_observerId).Returns(_ => new VersionedObserverState(
            _stateStorage.State with { Identifier = _observerId }, ObserverStateRevision.Unversioned));
        _eventStoreNamespaceStorage.Observers.Save(Arg.Any<ObserverState>(), Arg.Any<EventSequenceId>(), Arg.Any<ObserverStateRevision>()).Returns(_ => ObserverStateSaveResult.Saved(ObserverStateRevision.New()));
        _eventStoreNamespaceStorage.Observers.GetRunningStateChangedAt(Arg.Any<ObserverId>()).Returns(_ => _persistedRunningStateChangedAt);
        _eventStoreNamespaceStorage.Observers.SaveRunningStateChangedAt(Arg.Any<ObserverId>(), Arg.Any<DateTimeOffset?>(), Arg.Any<EventSequenceId>()).Returns(call =>
        {
            _persistedRunningStateChangedAt = call.ArgAt<DateTimeOffset?>(1);
            return true;
        });
        _eventStoreNamespaceStorage.FailedPartitions.GetFor(_observerId).Returns(_ => _failedPartitionsStorage.State);

        _eventSequence.GetTailSequenceNumber().Returns(EventSequenceNumber.Unavailable);
        _eventSequenceStorage.GetTailSequenceNumber().Returns(EventSequenceNumber.Max);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(EventSequenceNumber.Unavailable);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>()).Returns(EventSequenceNumber.Unavailable);

        _jobsManager.GetJobs(Arg.Any<JobQuery>())
            .Returns(Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty));

        _observer = await _silo.CreateGrainAsync<Observer>(_observerKey);
        await _observer.ReportAlertState();
        _observerAlerts.ClearReceivedCalls();

        _storageStats.ResetCounts();
        _failedPartitionsStorageStats.ResetCounts();
    }

    /// <summary>
    /// Simulates the observer grain being deactivated and then activated again in a fresh silo, with the persisted
    /// state, definition and failed partitions carried over from the grain that was deactivated.
    /// </summary>
    /// <returns>The reactivated <see cref="Observer"/>, which also becomes the observer under specification.</returns>
    protected async Task<Observer> Reactivate()
    {
        await _observer.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.ApplicationRequested, "Spec"), default);

        return await Crash();
    }

    void ConfigureDefaultJobStorage()
    {
        _jobStorage.GetJob(Arg.Any<JobId>()).Returns(call => Task.FromResult<Catch<JobState, Cratis.Choreography.Storage.Jobs.JobError>>(new JobState
        {
            Id = call.Arg<JobId>(),
            Status = JobStatus.Running
        }));

        // By default the namespace has no outstanding jobs. It is a separate stub from the jobs manager's lookup, which some
        // specs block, and it reports success: a failed listing is distinguishable from an empty one.
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty)));
    }

    /// <summary>
    /// Makes both the jobs manager and the job storage list the given jobs, whatever the query.
    /// </summary>
    /// <param name="jobs">The jobs to list.</param>
    protected void HasOutstandingJobs(params JobState[] jobs)
    {
        // A deleted job is gone from the next listing.
        var listed = jobs.ToList();
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult<IImmutableList<JobState>>(listed.ToImmutableList()));
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(listed.ToImmutableList())));
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(call =>
        {
            listed.RemoveAll(_ => _.Id == call.Arg<JobId>());
            return Task.CompletedTask;
        });
    }

    protected void ApplyAlertReports() => _observerAlerts.Configure().Reconcile(Arg.Any<ObserverAlertSnapshot>()).Returns(call =>
    {
        // NSubstitute also invokes an existing return callback with matcher placeholders during reconfiguration.
        return call[0] is ObserverAlertSnapshot snapshot
            ? new ObserverAlertReceipt(snapshot.LifecycleId, snapshot.Revision, ObserverAlertReconciliation.Applied)
            : new ObserverAlertReceipt(Guid.Empty, 0, ObserverAlertReconciliation.RetryRequired);
    });

    protected void FailAlertReports(Exception error) => _observerAlerts.Configure().Reconcile(Arg.Any<ObserverAlertSnapshot>()).Returns(Task.FromException<ObserverAlertReceipt>(error));

    protected Task<bool> ReportAlerts() => _observer.ReportAlertState();

    /// <summary>
    /// Gets the observer state as it was last persisted, which a crash carries over to the fresh activation.
    /// </summary>
    /// <remarks>
    /// The default storage shares its state with the activation, so it is also the activation's state.
    /// </remarks>
    protected virtual ObserverState PersistedObserverState => _stateStorage.State;

    /// <summary>
    /// Configures the storage of the fresh silo a crash activates the observer in.
    /// </summary>
    /// <param name="silo">The fresh <see cref="TestKitSilo"/>.</param>
    /// <param name="persistedState">The observer state carried over.</param>
    protected virtual void ConfigureStorage(TestKitSilo silo, ObserverState persistedState)
    {
    }

    /// <summary>
    /// Discards activation memory without running OnDeactivateAsync or its flushes.
    /// </summary>
    /// <param name="resetStorageStatistics">Whether to reset the write counts after activation.</param>
    /// <param name="keepReminders">Whether the new activation uses the same durable reminder store.</param>
    /// <returns>The fresh activation backed by copies of the stored records.</returns>
    protected async Task<Observer> Crash(bool resetStorageStatistics = true, bool keepReminders = false)
    {
        var stored = PersistedObserverState;
        var persistedState = stored with
        {
            ReplayingPartitions = stored.ReplayingPartitions.ToHashSet(),
            CatchingUpPartitions = stored.CatchingUpPartitions.ToHashSet(),
            InFlightPartitions = stored.InFlightPartitions.ToHashSet()
        };
        var persistedDefinition = _definitionStorage.State with { EventTypes = _definitionStorage.State.EventTypes.ToArray() };
        var persistedFailures = new FailedPartitions
        {
            Partitions = _failedPartitionsStorage.State.Partitions.Select(partition => new FailedPartition
            {
                Id = partition.Id,
                ObserverId = partition.ObserverId,
                Partition = partition.Partition,
                IsQuarantined = partition.IsQuarantined,
                IsResolved = partition.IsResolved,
                Attempts = partition.Attempts.ToArray(),
                WebhookDisposition = partition.WebhookDisposition,
                WebhookRecoveryId = partition.WebhookRecoveryId,
                AttemptsBeforeBudgetReset = partition.AttemptsBeforeBudgetReset,
                Deferral = partition.Deferral,
                RecoveryCursor = partition.RecoveryCursor,
                ReplayEpoch = partition.ReplayEpoch,
                ReplayUpTo = partition.ReplayUpTo,
                RetryStart = partition.RetryStart
            }).ToArray()
        };

        var reminders = _silo.ReminderRegistry;
        _silo = new();
        if (keepReminders) _silo.AddService<IReminderRegistry>(reminders);
        AddServices(_silo);
        ConfigureStorage(_silo, persistedState);
        _stateStorage = _silo.StorageManager.GetStorage<ObserverState>(typeof(Observer).FullName);
        _stateStorage.State = persistedState;
        _definitionStorage = _silo.StorageManager.GetStorage<ObserverDefinition>(nameof(ObserverDefinition));
        _definitionStorage.State = persistedDefinition;
        _failedPartitionsStorage = _silo.StorageManager.GetStorage<FailedPartitions>(nameof(FailedPartition));
        _failedPartitionsStorage.State = persistedFailures;
        _failedPartitionsState = persistedFailures;

        _observer = await _silo.CreateGrainAsync<Observer>(_observerKey);
        if (resetStorageStatistics)
        {
            _storageStats.ResetCounts();
        }
        return _observer;
    }

    protected void GivenFailedEventAt(Key partition, EventSequenceNumber sequenceNumber, EventType eventType) =>
        _eventSequenceStorage.GetEventAt(sequenceNumber).Returns(
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(eventType, sequenceNumber) with
            {
                Context = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(eventType, sequenceNumber).Context with
                {
                    EventSourceId = partition.ToString()
                }
            });

    protected void CheckStartedCatchupJob(EventSequenceNumber lastHandled, Key _partition) => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ =>
                _.ObserverKey == _observerKey &&
                _.Key == _partition &&
                _.FromSequenceNumber == lastHandled.Next() &&
                _.EventTypes.SequenceEqual(_definitionStorage.State.EventTypes) &&
                _.ReaderScope != null &&
                _.ReaderScope.EventTypes.SequenceEqual(_definitionStorage.State.EventTypes)));

    protected void CheckDidNotStartCatchupJob() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());

    protected void EventSequenceHasNextEvent(EventSequenceNumber sequenceNumber) => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(sequenceNumber.Next(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
        .Returns(sequenceNumber.Next());

    protected void EventSequenceDoesNotHaveNextEvent(EventSequenceNumber sequenceNumber) => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(sequenceNumber.Next(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
        .Returns(EventSequenceNumber.Unavailable);

    static Cratis.Chronicle.Namespaces.INamespaces CreateExistingNamespaces()
    {
        var namespaces = Substitute.For<Cratis.Chronicle.Namespaces.INamespaces>();
        namespaces.GetCanonical(Arg.Any<EventStoreNamespaceName>()).Returns(_ => (EventStoreNamespaceName?)_.Arg<EventStoreNamespaceName>());
        namespaces.EnsureCanonical(Arg.Any<EventStoreNamespaceName>()).Returns(_ => _.Arg<EventStoreNamespaceName>());
        return namespaces;
    }
}
