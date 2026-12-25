// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.given;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexes.given;

/// <summary>
/// An event store with one namespace holding the event log and the outbox. Which sequences are reindexed is decided
/// from what the namespace holds, not from what any active grain knows; a sequence's grain is only asked to refresh
/// its constraints before its reindex starts.
/// </summary>
public class an_event_store_with_a_log_and_an_outbox : Specification
{
    protected ConstraintIndexes _constraintIndexes;
    protected IGrainFactory _grainFactory;
    protected IStorage _storage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected INamespaces _namespaces;
    protected IEventSequences _eventSequences;
    protected IJobsManager _jobsManager;
    protected EventStoreName _eventStore;
    protected EventStoreNamespaceName _namespace;
    protected List<ReindexConstraintsRequest> _startedReindexes;
    protected IEventSequence _log;
    protected IEventSequence _outbox;
    protected IEventSequenceStorage _logStorage;
    protected IEventSequenceStorage _outboxStorage;
    protected List<string> _calls;
    protected CapturingLogger<ConstraintIndexes> _logger;

    void Establish()
    {
        _eventStore = "some-event-store";
        _namespace = "some-namespace";
        _startedReindexes = [];
        _calls = [];
        _logger = new CapturingLogger<ConstraintIndexes>();

        _grainFactory = Substitute.For<IGrainFactory>();
        _storage = Substitute.For<IStorage>();
        _namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _namespaces = Substitute.For<INamespaces>();
        _eventSequences = Substitute.For<IEventSequences>();
        _jobsManager = Substitute.For<IJobsManager>();

        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _storage.GetEventStore(_eventStore).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(_namespace).Returns(_namespaceStorage);
        _namespaceStorage.HasData().Returns(true);
        _logStorage = StorageFor(EventSequenceId.Log);
        _outboxStorage = StorageFor(EventSequenceId.Outbox);

        _grainFactory.GetGrain<INamespaces>(_eventStore).Returns(_namespaces);
        _namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([_namespace]));

        _grainFactory.GetGrain<IEventSequences>(0, new EventSequencesKey(_eventStore, _namespace)).Returns(_eventSequences);
        _eventSequences.GetEventSequences().Returns(Task.FromResult<IEnumerable<EventSequenceId>>([EventSequenceId.Log, EventSequenceId.Outbox]));

        _grainFactory.GetGrain<IJobsManager>(0, new JobsManagerKey(_eventStore, _namespace)).Returns(_jobsManager);
        _grainFactory.ForwardReindexAdmissionTo(_jobsManager);
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList<JobState>.Empty);
        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Do<ReindexConstraintsRequest>(request =>
            {
                _startedReindexes.Add(request);
                _calls.Add($"reindex {request.EventSequenceId}");
            }))
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

        _log = EventSequenceFor(EventSequenceId.Log);
        _outbox = EventSequenceFor(EventSequenceId.Outbox);

        _constraintIndexes = new ConstraintIndexes(_grainFactory, _storage, _logger);
    }

    IEventSequenceStorage StorageFor(EventSequenceId eventSequenceId)
    {
        var sequenceStorage = Substitute.For<IEventSequenceStorage>();
        sequenceStorage.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamId?>(),
            Arg.Any<EventStreamType?>()).Returns(_ =>
            {
                _calls.Add($"tail {eventSequenceId}");
                return Task.FromResult(EventSequenceNumber.First);
            });
        _namespaceStorage.GetEventSequence(eventSequenceId).Returns(sequenceStorage);
        return sequenceStorage;
    }

    IEventSequence EventSequenceFor(EventSequenceId eventSequenceId)
    {
        var eventSequence = Substitute.For<IEventSequence>();
        eventSequence.RefreshConstraints().Returns(_ =>
        {
            _calls.Add($"refresh {eventSequenceId}");
            return Task.CompletedTask;
        });
        _grainFactory.GetGrain<IEventSequence>((string)new EventSequenceKey(eventSequenceId, _eventStore, _namespace), Arg.Any<string?>()).Returns(eventSequence);
        return eventSequence;
    }

    protected static UniqueConstraintDefinition UniqueEmail(params EventSequenceId[] eventSequences) =>
        new("UniqueEmail", [new UniqueConstraintEventDefinition("InvitationSent", ["email"])])
        {
            EventSequences = eventSequences
        };
}
