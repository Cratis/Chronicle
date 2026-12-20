// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor.given;

public class a_reactor : Specification
{
    protected EventTypeGenerationMigrationReactor _reactor;
    protected IJobsManager _jobsManager;
    protected IJobStorage _jobStorage;
    protected ImmutableList<JobState> _outstanding = ImmutableList<JobState>.Empty;
    protected EventTypeGenerationAdded _event;
    protected EventContext _context;
    IStorage _storage;

    void Establish()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        _jobsManager = Substitute.For<IJobsManager>();
        grainFactory.GetGrain<IJobsManager>(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>()).Returns(_jobsManager);
        _jobsManager
            .Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(Arg.Any<BackfillEventTypeGenerationsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _storage = Substitute.For<IStorage>();
        _jobStorage = Substitute.For<IJobStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).GetNamespace(Arg.Any<EventStoreNamespaceName>()).Jobs.Returns(_jobStorage);
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_outstanding)));
        _reactor = new EventTypeGenerationMigrationReactor(grainFactory, _storage, Substitute.For<ILogger<EventTypeGenerationMigrationReactor>>());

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
    }
}
