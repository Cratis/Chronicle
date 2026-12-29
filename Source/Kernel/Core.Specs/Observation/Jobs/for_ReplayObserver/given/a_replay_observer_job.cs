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
using Cratis.Chronicle.Releases;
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

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

public class a_replay_observer_job : Specification
{
    protected TestKitSilo _silo = new();
    protected TestableReplayObserver _job;
    protected IObserverServiceClient _replayServiceClient;
    protected IObserver _observer;
    protected IChronicleStorage _storage;
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected EventSequenceNumber _lastEvent = 1000UL;
    protected IClusterReleases _clusterReleases;
    protected IJobStorage _jobStorage;
    protected IJobStepStorage _jobStepStorage;
    protected IJobTypes _jobTypes;
    protected IObserverKeyIndexes _keyIndexes;
    protected IObserverKeyIndex _keyIndex;
    protected JobId _jobId;
    protected JobKey _jobKey;
    protected ReplayObserverRequest _request;
    protected IStorage<JobStateWithLastHandledEvent> _stateStorage;

    protected static IObserverKeys CreateKeys(params Key[] keys) => new ObserverKeysForTesting(keys);

    /// <summary>
    /// Gives derived specifications a chance to register services before the job grain is created.
    /// </summary>
    protected virtual void ConfigureSilo()
    {
    }

    protected void GivenEarlierReplays(params JobState[] replays) => _jobStorage.GetJobs(Arg.Any<JobQuery>())
        .Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Success(replays.ToImmutableList())));

    protected void GivenEarlierReplaysCannotBeRead() => _jobStorage.GetJobs(Arg.Any<JobQuery>())
        .Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Failed(new TimeoutException())));

    /// <summary>
    /// Creates a replay of the observer that ended before this job, an hour after it started.
    /// </summary>
    /// <param name="hoursAgo">How long ago it started.</param>
    /// <param name="status">How it ended.</param>
    /// <param name="failure">What failed it, if anything did.</param>
    /// <returns>The stored job.</returns>
    protected JobState EarlierReplay(int hoursAgo, JobStatus status, Exception? failure = null) => new()
    {
        Id = JobId.New(),
        Status = status,
        Created = DateTimeOffset.UtcNow.AddHours(-hoursAgo),
        StatusChanges =
        [
            new JobStatusChanged
            {
                Status = status,
                Occurred = DateTimeOffset.UtcNow.AddHours(1 - hoursAgo),
                ExceptionMessages = failure?.GetAllMessages() ?? []
            }
        ],
        Request = _request
    };

    protected JobState UnconfirmedReplay(int hoursAgo) => EarlierReplay(hoursAgo, JobStatus.Failed, ReplayCouldNotBeEnded.PromotionNotConfirmed(null));

    /// <summary>
    /// Creates a replay of the observer that ended successfully and recorded that it put its read model in place.
    /// </summary>
    /// <param name="hoursAgo">How long ago it started.</param>
    /// <returns>The stored job.</returns>
    protected JobState PromotedReplay(int hoursAgo)
    {
        var replay = EarlierReplay(hoursAgo, JobStatus.CompletedSuccessfully);
        return new JobStateWithLastHandledEvent
        {
            Id = replay.Id,
            Status = replay.Status,
            Created = replay.Created,
            StatusChanges = replay.StatusChanges,
            Request = replay.Request,
            ReadModelReplaced = true
        };
    }

    async Task Establish()
    {
        _jobId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        _jobKey = new("event-store", "namespace");

        var observerKey = new ObserverKey("observer-id", "event-store", "namespace", EventSequenceId.Log);
        _request = new(
            observerKey,
            ObserverType.Projection,
            []);

        _replayServiceClient = Substitute.For<IObserverServiceClient>();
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

        GivenEarlierReplays();

        _jobTypes.GetFor(Arg.Any<Type>())
            .Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("ReplayObserver")));

        _silo.AddService(new JsonSerializerOptions());
        _silo.AddService(_replayServiceClient);
        _clusterReleases = Substitute.For<IClusterReleases>();
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ContinuedReplays, 1)], 0, 0));
        _silo.AddService(_clusterReleases);
        _silo.AddService(_storage);
        _silo.AddService(_jobTypes);
        _silo.AddService(NullLogger<IJob>.Instance);
        _silo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);

        var loggerFactory = Substitute.For<ILoggerFactory>();
        _silo.AddService(loggerFactory);
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(NullLogger.Instance);

        _observer = Substitute.For<IObserver>();
        _observer.GetState().Returns(ObserverState.Empty with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, _jobId, new(1), EventSequenceNumber.First, [])
        });
        _observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed);
        _silo.AddProbe(_ => _observer);

        _stateStorage = _silo.StorageManager.GetStorage<JobStateWithLastHandledEvent>(
            typeof(TestableReplayObserver).FullName!);

        ConfigureSilo();
        _job = await _silo.CreateGrainAsync<TestableReplayObserver>(_jobId, _jobKey);
    }
}
