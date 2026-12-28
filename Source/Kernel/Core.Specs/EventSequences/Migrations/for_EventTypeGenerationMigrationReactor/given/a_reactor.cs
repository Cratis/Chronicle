// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using StorageJobStepError = Cratis.Choreography.Storage.Jobs.JobStepError;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor.given;

public class a_reactor : Specification
{
    protected static readonly EventStoreNamespaceName OtherNamespace = "tenant-b";
    protected EventTypeGenerationMigrationReactor _reactor;
    protected IJobsManager _jobsManager;
    protected IJobStorage _jobStorage;
    protected IJobStepStorage _jobSteps;
    protected ImmutableList<JobStepState> _steps = ImmutableList<JobStepState>.Empty;
    protected BackfillEventTypeGenerationsStepState _typedStep;
    protected Dictionary<EventStoreNamespaceName, (IJobsManager Manager, IJobStorage Storage)> _jobs = [];
    protected IEnumerable<EventStoreNamespaceName> _namespaces = [EventStoreNamespaceName.Default];
    protected ImmutableList<JobState> _outstanding = ImmutableList<JobState>.Empty;
    protected EventTypeGenerationAdded _event;
    protected EventContext _context;

    void Establish()
    {
        _event = new EventTypeGenerationAdded("backfilled-type", 2, "{}");
        _context = EventContext.From(
            new EventStoreName("some-event-store"),
            EventStoreNamespaceName.Default,
            EventType.Unknown,
            EventSourceType.Default,
            new EventSourceId("migration"),
            EventStreamType.All,
            EventStreamId.Default,
            EventSequenceNumber.First,
            new CorrelationId(Guid.NewGuid()));

        var grainFactory = Substitute.For<IGrainFactory>();
        var namespaces = Substitute.For<INamespaces>();
        grainFactory.GetGrain<INamespaces>(_context.EventStore.Value).Returns(namespaces);
        namespaces.GetAll().Returns(_ => Task.FromResult(_namespaces));

        var storage = Substitute.For<IStorage>();
        var store = storage.GetEventStore(_context.EventStore);
        foreach (var @namespace in new[] { EventStoreNamespaceName.Default, OtherNamespace })
        {
            var jobs = Substitute.For<IJobsManager>();
            grainFactory.GetGrain<IJobsManager>(0, new JobsManagerKey(_context.EventStore, @namespace)).Returns(jobs);
            jobs.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(Arg.Any<BackfillEventTypeGenerationsRequest>())
                .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

            var jobStorage = Substitute.For<IJobStorage>();
            var namespaceStorage = store.GetNamespace(@namespace);
            namespaceStorage.Jobs.Returns(jobStorage);
            var jobSteps = Substitute.For<IJobStepStorage>();
            namespaceStorage.JobSteps.Returns(jobSteps);
            jobSteps.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>()).Returns(_ =>
                Catch<IImmutableList<JobStepState>>.Success(@namespace == EventStoreNamespaceName.Default ? _steps : ImmutableList<JobStepState>.Empty));
            jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(
                @namespace == EventStoreNamespaceName.Default ? _outstanding : ImmutableList<JobState>.Empty)));
            _jobs.Add(@namespace, (jobs, jobStorage));
        }

        (_jobsManager, _jobStorage) = _jobs[EventStoreNamespaceName.Default];
        _jobSteps = store.GetNamespace(EventStoreNamespaceName.Default).JobSteps;
        _jobSteps.Read<BackfillEventTypeGenerationsStepState>(Arg.Any<JobId>(), Arg.Any<JobStepId>()).Returns(_ =>
            Catch<BackfillEventTypeGenerationsStepState, StorageJobStepError>.Success(_typedStep));
        _reactor = new EventTypeGenerationMigrationReactor(grainFactory, storage, Substitute.For<ILogger<EventTypeGenerationMigrationReactor>>());
    }
}
