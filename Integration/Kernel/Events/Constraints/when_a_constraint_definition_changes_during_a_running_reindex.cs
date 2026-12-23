// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using ConstraintName = Cratis.Chronicle.Concepts.Events.Constraints.ConstraintName;
using ConstraintsGrain = KernelCore::Cratis.Chronicle.Events.Constraints.IConstraints;
using context = Cratis.Chronicle.Kernel.Integration.Events.Constraints.when_a_constraint_definition_changes_during_a_running_reindex.context;
using EventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using JobId = Cratis.Choreography.Jobs.JobId;
using OperatorReindex = Cratis.Chronicle.Events.Constraints.Operator.ReindexConstraints;
using UniqueConstraintDefinition = Cratis.Chronicle.Concepts.Events.Constraints.UniqueConstraintDefinition;

namespace Cratis.Chronicle.Kernel.Integration.Events.Constraints;

[Collection(given.OverlappingReindexCollection.Name)]
public class when_a_constraint_definition_changes_during_a_running_reindex(context context) : Given<context>(context)
{
    public class context(given.OverlappingReindexFixture fixture) : Specification<given.OverlappingReindexFixture>(fixture)
    {
        public int ActiveJobsHoldingTheConstraint;
        public int MostJobsRebuildingTheConstraintAtOnce;
        public IEnumerable<KernelCore::Cratis.Chronicle.EventSequences.AppendError> ErrorsWhileRebuilding;
        public bool DuplicateRejected;
        public bool DistinctAccepted;

        readonly RebuildHandoffGate _gate = new();
        readonly EventSequenceId _sequenceId = $"overlapping-reindex-{Guid.NewGuid():N}";
        readonly EventType _claimedByA = new($"email-claim-recorded-{Guid.NewGuid():N}", EventTypeGeneration.First);
        readonly EventType _claimedByB = new($"phone-claim-recorded-{Guid.NewGuid():N}", EventTypeGeneration.First);
        readonly EventType _claimedByC = new($"username-claim-recorded-{Guid.NewGuid():N}", EventTypeGeneration.First);
        readonly ConstraintName _a = $"overlap-a-{Guid.NewGuid():N}";
        readonly ConstraintName _b = $"overlap-b-{Guid.NewGuid():N}";
        readonly ConstraintName _c = $"overlap-c-{Guid.NewGuid():N}";

        protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton<IOutgoingGrainCallFilter>(_gate);

        UniqueConstraintDefinition Definition(ConstraintName name, EventType type, params string[] properties) =>
            new(name, [new(type.Id, properties)]) { EventSequences = [_sequenceId] };

        Task<JobId> Reindex(params ConstraintName[] names) =>
            new OperatorReindex(Constants.EventStore, Concepts.EventStoreNamespaceName.Default, _sequenceId, [.. names.Select(name => name.Value)])
                .Handle(GrainFactory, Services.GetRequiredService<KernelCore::Cratis.Chronicle.Events.Constraints.IConstraintIndexes>());

        Task WaitForJobs() => EventStore.Jobs.WaitForThereToBeNoJobs(TimeSpan.FromSeconds(30), Cratis.Chronicle.Jobs.JobStatus.CompletedSuccessfully);

        async Task Establish()
        {
            var eventStore = (Concepts.EventStoreName)Constants.EventStore;
            var store = Services.GetRequiredService<IStorage>().GetEventStore(eventStore);
            foreach (var type in new[] { _claimedByA, _claimedByB, _claimedByC })
            {
                await store.EventTypes.Register(type, new JsonSchema());
            }

            await GrainFactory.GetGrain<ConstraintsGrain>(eventStore).Register(
            [
                Definition(_a, _claimedByA, "email", "name"),
                Definition(_b, _claimedByB, "email"),
                Definition(_c, _claimedByC, "email", "name")
            ]);
            await WaitForJobs();

            var content = new ExpandoObject();
            var values = (IDictionary<string, object?>)content;
            values["email"] = "reserved@example.com";
            values["name"] = "first";
            await store.GetNamespace(Concepts.EventStoreNamespaceName.Default).GetEventSequence(_sequenceId).Append(
                EventSequenceNumber.First,
                EventSourceType.Default,
                "owner",
                EventStreamType.All,
                EventStreamId.Default,
                _claimedByA,
                CorrelationId.New(),
                [],
                [],
                [],
                DateTimeOffset.UtcNow,
                new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = content },
                new Dictionary<EventTypeGeneration, EventHash>());

            _gate.Arm(_sequenceId.Value, _a);
        }

        async Task Because()
        {
            var eventStore = (Concepts.EventStoreName)Constants.EventStore;
            var sequence = GrainFactory.GetEventSequence(_sequenceId, eventStore, Concepts.EventStoreNamespaceName.Default);
            Task<KernelCore::Cratis.Chronicle.EventSequences.AppendResult> Append(string source, string email, string name) =>
                sequence.Append(EventSourceType.Default, source, EventStreamType.All, EventStreamId.Default, _claimedByA, new JsonObject { ["email"] = email, ["name"] = name }, CorrelationId.New(), [], Identity.System, [], ConcurrencyScope.None);

            try
            {
                await Reindex(_a, _b);
                await _gate.Held.WaitAsync(TimeSpan.FromSeconds(30));

                // Nothing asks again: the registration alone has to queue the constraint that is being rebuilt.
                await GrainFactory.GetGrain<ConstraintsGrain>(eventStore).Register(
                [
                    Definition(_a, _claimedByA, "email"),
                    Definition(_b, _claimedByB, "email"),
                    Definition(_c, _claimedByC, "email")
                ]);

                var jobs = KernelCore::Cratis.Chronicle.Jobs.JobsManagerExtensions.GetJobsManager(GrainFactory, eventStore, Concepts.EventStoreNamespaceName.Default);
                var outstanding = await KernelCore::Cratis.Chronicle.Observation.JobsManagerExtensions.GetOutstandingJobsOf<KernelCore::Cratis.Chronicle.Events.Constraints.IReindexConstraints>(jobs);
                ActiveJobsHoldingTheConstraint = outstanding.Count(job =>
                    job.Request is KernelCore::Cratis.Chronicle.Events.Constraints.ReindexConstraintsRequest request &&
                    request.EventSequenceId == _sequenceId &&
                    request.Changes.Any(change => change.Name == _a));

                ErrorsWhileRebuilding = (await Append("early", "early@example.com", "early")).Errors;
            }
            finally
            {
                _gate.Release();
            }

            // The deferred rebuild is the second one for the constraint; only then is "no jobs" the final state.
            await _gate.DeferredRebuildFinished.WaitAsync(TimeSpan.FromSeconds(30));
            await WaitForJobs();
            MostJobsRebuildingTheConstraintAtOnce = _gate.MostAtOnce;
            DuplicateRejected = (await Append("challenger", "reserved@example.com", "another")).HasConstraintViolations;
            DistinctAccepted = (await Append("newcomer", "other@example.com", "first")).IsSuccess;
        }
    }

    [Fact] void should_have_one_active_job_holding_the_constraint() => Context.ActiveJobsHoldingTheConstraint.ShouldEqual(1);
    [Fact] void should_never_rebuild_the_constraint_in_two_jobs_at_once() => Context.MostJobsRebuildingTheConstraintAtOnce.ShouldEqual(1);
    [Fact] void should_refuse_a_governed_append_while_rebuilding() => Context.ErrorsWhileRebuilding.ShouldContainOnly(KernelCore::Cratis.Chronicle.EventSequences.AppendError.ConstraintIndexUnavailable);
    [Fact] void should_reject_a_duplicate_under_the_new_definition() => Context.DuplicateRejected.ShouldBeTrue();
    [Fact] void should_accept_a_distinct_value() => Context.DistinctAccepted.ShouldBeTrue();

    /// <summary>
    /// Holds the first rebuild of one constraint before it hands the index back, so its job stays running.
    /// </summary>
    /// <remarks>
    /// It holds the call on the way out of the job step, so the event sequence stays free to answer appends.
    /// </remarks>
    public class RebuildHandoffGate : IOutgoingGrainCallFilter
    {
        readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly TaskCompletionSource _deferredRebuildFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly HashSet<JobId> _rebuilding = [];
        readonly Lock _lock = new();
        string? _sequence;
        ConstraintName? _constraint;
        int _handoffs;

        public Task Held => _held.Task;
        public Task DeferredRebuildFinished => _deferredRebuildFinished.Task;
        public int MostAtOnce { get; private set; }

        public void Arm(string sequence, ConstraintName constraint)
        {
            _sequence = sequence;
            _constraint = constraint;
        }

        public void Release() => _released.TrySetResult();

        public async Task Invoke(IOutgoingGrainCallContext context)
        {
            if (_sequence is null ||
                context.MethodName is not ("ConstraintIndexRebuildStarting" or "ConstraintIndexRebuilt") ||
                !context.TargetId.ToString().Contains(_sequence, StringComparison.Ordinal) ||
                !((IEnumerable<ConstraintName>)context.Request.GetArgument(1)!).Contains(_constraint!))
            {
                await context.Invoke();
                return;
            }

            var job = ((KernelCore::Cratis.Chronicle.EventSequences.ConstraintIndexRebuildRunId)context.Request.GetArgument(0)!).JobId!;
            if (context.MethodName == "ConstraintIndexRebuildStarting")
            {
                lock (_lock)
                {
                    _rebuilding.Add(job);
                    MostAtOnce = Math.Max(MostAtOnce, _rebuilding.Count);
                }

                await context.Invoke();
                return;
            }

            var handoff = Interlocked.Increment(ref _handoffs);
            if (handoff == 1)
            {
                _held.TrySetResult();
                await _released.Task;
            }

            await context.Invoke();
            lock (_lock)
            {
                _rebuilding.Remove(job);
            }

            if (handoff == 2)
            {
                _deferredRebuildFinished.TrySetResult();
            }
        }
    }
}
