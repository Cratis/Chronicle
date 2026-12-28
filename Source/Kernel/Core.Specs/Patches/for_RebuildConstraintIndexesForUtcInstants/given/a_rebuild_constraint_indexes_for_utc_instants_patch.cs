// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.given;

public class a_rebuild_constraint_indexes_for_utc_instants_patch : Specification
{
    protected const string PlainPropertySchema = """{"type":"object","properties":{"value":{"type":"string"}}}""";
    protected const string DateTimePropertySchema = """{"type":"object","properties":{"value":{"type":"string","format":"date-time"}}}""";

    protected RebuildConstraintIndexesForUtcInstants _patch;
    protected IStorage _storage;
    protected IGrainFactory _grainFactory;
    protected IConstraintsStorage _constraintsStorage;
    protected IEventTypesStorage _eventTypesStorage;
    protected IJobsManager _jobsManager;
    protected IEventSequences _eventSequences;

    void Establish()
    {
        EventStoreName eventStore = "some-event-store";
        EventStoreNamespaceName namespaceName = "some-namespace";
        _storage = Substitute.For<IStorage>();
        _grainFactory = Substitute.For<IGrainFactory>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _constraintsStorage = Substitute.For<IConstraintsStorage>();
        _eventTypesStorage = Substitute.For<IEventTypesStorage>();
        var namespaces = Substitute.For<INamespaces>();
        _jobsManager = Substitute.For<IJobsManager>();
        _eventSequences = Substitute.For<IEventSequences>();

        _storage.GetEventStores().Returns(Task.FromResult<IEnumerable<EventStoreName>>([eventStore]));
        _storage.GetEventStore(eventStore).Returns(eventStoreStorage);
        eventStoreStorage.Constraints.Returns(_constraintsStorage);
        eventStoreStorage.EventTypes.Returns(_eventTypesStorage);
        _grainFactory.GetGrain<INamespaces>(eventStore).Returns(namespaces);
        namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([namespaceName]));
        _grainFactory.GetGrain<IEventSequences>(0, new EventSequencesKey(eventStore, namespaceName)).Returns(_eventSequences);
        _eventSequences.GetEventSequences().Returns(Task.FromResult<IEnumerable<EventSequenceId>>([]));
        _grainFactory.GetGrain<IJobsManager>(0, new JobsManagerKey(eventStore, namespaceName)).Returns(_jobsManager);
        _grainFactory.ForwardReindexAdmissionTo(_jobsManager);
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList<JobState>.Empty);
        _jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

        _patch = new RebuildConstraintIndexesForUtcInstants(_storage, _grainFactory, NullLogger<RebuildConstraintIndexesForUtcInstants>.Instance);
    }

    protected void RegisterSchemas(EventTypeId eventType, params string[] schemas)
    {
        var generations = schemas.Select((schema, index) => new EventTypeSchema(
            new(eventType, (uint)index + 1), EventTypeOwner.Client, EventTypeSource.Code, JsonSchema.FromJson(schema))).ToArray();
        _eventTypesStorage.GetAllGenerationsForEventType(Arg.Is<EventType>(_ => _.Id == eventType))
            .Returns(Task.FromResult<IEnumerable<EventTypeSchema>>(generations));
    }
}
