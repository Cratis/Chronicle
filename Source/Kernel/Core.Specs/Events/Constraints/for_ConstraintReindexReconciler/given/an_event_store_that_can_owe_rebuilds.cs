// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Imports.for_Import.given;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.BroadcastChannel;
using Orleans.TestKit;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexReconciler.given;

/// <summary>
/// An event store whose namespaces hold events in their event log. Everything that is stored survives <see cref="StartKernel"/>;
/// the grains do not.
/// </summary>
public class an_event_store_that_can_owe_rebuilds : Specification
{
    protected const string EventStore = "some-event-store";
    protected const string First = "first";
    protected const string Second = "second";

    protected readonly SettableTime _time = new() { Now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero) };
    protected readonly List<(string Namespace, ReindexConstraintsRequest Request)> _started = [];
    protected readonly Dictionary<string, IConstraintReindexAdmission> _admissions = [];
    protected readonly Dictionary<string, IEventStoreNamespaceStorage> _namespaceStorages = [];
    protected ConstraintsStorage _definitions;
    protected ConstraintReindexObligationStorage _obligations;
    protected CapturingLogger<ConstraintReindexReconciler> _logger;
    protected IEventStoreStorage _eventStoreStorage;
    protected INamespaces _namespaces;
    protected ConstraintIndexes _constraintIndexes;
    protected Constraints _constraints;
    protected ConstraintReindexReconciler _reconciler;
    protected Func<int, bool> _canSaveDefinition = _ => true;
    protected bool _canReadDefinitions = true;

    readonly Dictionary<string, List<JobState>> _jobs = [];
    IStorage _storage;
    IClusterReleases _releases;
    IGrainFactory _grainFactory;

    protected virtual IReadOnlyList<string> Namespaces => [First];

    protected IEnumerable<string> StartedNames => _started.SelectMany(_ => _.Request.Changes).Select(_ => _.Name.Value);

    async Task Establish()
    {
        _definitions = new();
        _obligations = new();
        _logger = new();
        _storage = Substitute.For<IStorage>();
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _storage.GetEventStore(EventStore).Returns(_eventStoreStorage);
        _eventStoreStorage.Constraints.Returns(_definitions);
        _eventStoreStorage.ConstraintReindexObligations.Returns(_obligations);
        _releases = Substitute.For<IClusterReleases>();
        ClusterRuns(ClusterReleaseBoundary.ConstraintReindexObligations);

        _grainFactory = Substitute.For<IGrainFactory>();
        _namespaces = Substitute.For<INamespaces>();
        _namespaces.GetAll().Returns(Namespaces.Select(_ => new EventStoreNamespaceName(_)).ToArray());
        _grainFactory.GetGrain<INamespaces>(EventStore).Returns(_namespaces);
        _grainFactory.GetGrain<IConstraintReindexReconciler>(EventStore).Returns(_ => _reconciler);
        foreach (var @namespace in Namespaces)
        {
            _jobs[@namespace] = [];
            SetUpNamespace(@namespace);
        }

        _constraintIndexes = new(_grainFactory, _storage, NullLogger<ConstraintIndexes>.Instance, _releases);
        await StartKernel();
    }

    /// <summary>
    /// Start with new grains over what is stored. The admissions forget what they were waiting for, as their grains do.
    /// </summary>
    /// <param name="stopsBeforeRebuilding">Whether the kernel stops before a registration requests any rebuild.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task StartKernel(bool stopsBeforeRebuilding = false)
    {
        foreach (var @namespace in Namespaces)
        {
            SetUpAdmission(@namespace);
        }

        IConstraintIndexes indexes = _constraintIndexes;
        if (stopsBeforeRebuilding)
        {
            indexes = Substitute.For<IConstraintIndexes>();
            indexes
                .RebuildOwedIndexes(Arg.Any<EventStoreName>(), Arg.Any<IReadOnlyCollection<IConstraintDefinition>>(), Arg.Any<IReadOnlyCollection<IConstraintDefinition>>(), Arg.Any<IReadOnlyCollection<ConstraintIndexTarget>>())
                .Returns(new TaskCompletionSource<ConstraintReindexCoverage>().Task);
        }

        _constraints = await CreateConstraints(indexes);
        _reconciler = await CreateReconciler(_constraints);
    }

    protected async Task<ConstraintReindexReconciler> CreateReconciler(IConstraints constraints)
    {
        var silo = new TestKitSilo();
        silo.AddProbe<IConstraints>(_ => constraints);
        silo.AddService(_storage);
        silo.AddService<IConstraintIndexes>(_constraintIndexes);
        silo.AddService<ILogger<ConstraintReindexReconciler>>(_logger);
        silo.AddService(_releases);
        silo.AddService<TimeProvider>(_time);
        return await silo.CreateGrainAsync<ConstraintReindexReconciler>(EventStore);
    }

    protected void ClusterRuns(params SemanticVersion[] releases) =>
        _releases.Summarize().Returns(new ClusterReleaseSummary([.. releases.Select(_ => (_, 1))], 0, 0));

    protected void EndJobs()
    {
        foreach (var jobs in _jobs.Values)
        {
            jobs.Clear();
        }
    }

    protected void HoldWithJob(JobStatus status, UniqueConstraintDefinition definition) =>
        _jobs[First].Add(new() { Id = JobId.New(), Status = status, Request = new ReindexConstraintsRequest(EventSequenceId.Log, [Change(definition)]) });

    protected Task<IReadOnlyCollection<ConstraintReindexObligation>> Owed() => _obligations.GetAll();

    protected static ConstraintDefinitionChange Change(UniqueConstraintDefinition definition) =>
        new(definition.Name, true, [ConstraintChangeType.IndexedPropertiesChanged], ConstraintDefinitionComparison.ComputeRevision(definition));

    protected static UniqueConstraintDefinition Unique(string name, params string[] eventTypes) =>
        new(name, [.. eventTypes.Select(_ => new UniqueConstraintEventDefinition(_, ["email"]))])
        {
            EventSequences = [EventSequenceId.Log]
        };

    static string KeyFor(string @namespace) => new EventSequenceKey(EventSequenceId.Log, EventStore, @namespace);

    async Task<Constraints> CreateConstraints(IConstraintIndexes indexes)
    {
        var services = Substitute.For<IKeyedServiceProvider>();
        var client = Substitute.For<IClusterClient>();
        var broadcasts = Substitute.For<IBroadcastChannelProvider>();
        client.ServiceProvider.Returns(services);
        services.GetRequiredKeyedService(typeof(IBroadcastChannelProvider), WellKnownBroadcastChannelNames.ConstraintsChanged).Returns(broadcasts);
        broadcasts.GetChannelWriter<ConstraintsChanged>(Arg.Any<ChannelId>()).Returns(Substitute.For<IBroadcastChannelWriter<ConstraintsChanged>>());

        var state = new ConstraintsStateStorage(_definitions, saved => _canSaveDefinition(saved), () => _canReadDefinitions);
        await state.ReadStateAsync();
        var silo = new TestKitSilo();
        silo.Options.StorageFactory = _ => state;
        silo.AddService(client);
        silo.AddService(indexes);
        silo.AddService(_storage);
        silo.AddService<ILogger<Constraints>>(NullLogger<Constraints>.Instance);
        silo.AddService(_releases);
        silo.AddService<TimeProvider>(_time);
        return await silo.CreateGrainAsync<Constraints>(new ConstraintsKey(EventStore));
    }

    void SetUpNamespace(string @namespace)
    {
        var sequenceStorage = Substitute.For<IEventSequenceStorage>();
        sequenceStorage.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<EventStreamType?>()).Returns(EventSequenceNumber.First);
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        namespaceStorage.HasData().Returns(true);
        namespaceStorage.GetEventSequence(EventSequenceId.Log).Returns(sequenceStorage);
        _eventStoreStorage.GetNamespace(@namespace).Returns(namespaceStorage);
        _namespaceStorages[@namespace] = namespaceStorage;

        var eventSequences = Substitute.For<IEventSequences>();
        eventSequences.GetEventSequences().Returns([EventSequenceId.Log]);
        _grainFactory.GetGrain<IEventSequences>(0, new EventSequencesKey(EventStore, @namespace)).Returns(eventSequences);
        _grainFactory.GetGrain<IEventSequence>(KeyFor(@namespace), Arg.Any<string?>()).Returns(Substitute.For<IEventSequence>());
    }

    void SetUpAdmission(string @namespace)
    {
        var jobs = _jobs[@namespace];
        var jobsManager = Substitute.For<IJobsManager>();
        jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(call =>
            {
                var request = call.Arg<ReindexConstraintsRequest>();
                var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = request };
                jobs.Add(job);
                _started.Add((@namespace, request));
                return Result<JobId, StartJobError>.Success(job.Id);
            });
        var coordinator = new ConstraintReindexAdmissionCoordinator(
            EventSequenceId.Log,
            jobsManager,
            () => Task.FromResult<Catch<IImmutableList<JobState>>>(jobs.ToImmutableList()),
            _definitions.GetDefinitions,
            NullLogger.Instance);
        var admission = Substitute.For<IConstraintReindexAdmission>();
        admission.Request(Arg.Any<ReindexConstraintsRequest>()).Returns(call => coordinator.Request(call.Arg<ReindexConstraintsRequest>()));
        admission.Admit(Arg.Any<ReindexConstraintsRequest>()).Returns(call => coordinator.Admit(call.Arg<ReindexConstraintsRequest>()));
        _admissions[@namespace] = admission;
        _grainFactory.GetGrain<IConstraintReindexAdmission>(KeyFor(@namespace), Arg.Any<string?>()).Returns(admission);
    }
}
