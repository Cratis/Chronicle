// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill.given;

public class a_rerun_command : Specification
{
    protected static readonly EventTypeId _typeId = "registered-type";
    protected readonly CommandScenario<RerunEventTypeGenerationBackfill> _scenario = ChronicleCommandScenario.For<RerunEventTypeGenerationBackfill>();
    protected IGrainFactory _grainFactory;
    protected IJobsManager _jobs;
    protected IJobStorage _jobStorage;
    protected IStorage _storage;
    protected IEventStoreStorage _eventStore;
    protected readonly JobId _jobId = JobId.New();
    protected BackfillEventTypeGenerationsRequest _request;
    protected CommandResult _result;
    protected ImmutableList<JobState> _outstanding = ImmutableList<JobState>.Empty;

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _jobs = Substitute.For<IJobsManager>();
        _grainFactory.GetGrain<IJobsManager>(Arg.Any<long>(), Arg.Any<string>()).Returns(_jobs);
        _jobs.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(Arg.Do<BackfillEventTypeGenerationsRequest>(request => _request = request)).Returns(Result<JobId, StartJobError>.Success(_jobId));
        _scenario.Services.AddSingleton(_grainFactory);

        // The scenario registers only the operations policy; this command is guarded by the Administrator policy, whose
        // authorization is classified by the surface specs. Here the caller only has to be authenticated.
        _scenario.Services.AddAuthorizationCore(options => options.AddPolicy(WellKnownAuthorizationPolicies.Administrator, policy => policy.RequireAuthenticatedUser()));

        _storage = Substitute.For<IStorage>();
        _storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _eventStore = Substitute.For<IEventStoreStorage>();
        _eventStore.EventTypes.HasFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(true);
        _eventStore.Namespaces.IsListed(Arg.Any<EventStoreNamespaceName>()).Returns(true);
        _jobStorage = Substitute.For<IJobStorage>();
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_outstanding)));
        _eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Jobs.Returns(_jobStorage);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStore);
        _scenario.Services.AddSingleton(_storage);
    }

    async Task Destroy() => await _scenario.DisposeAsync();
}
