// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Orleans;
using Orleans.Runtime;

using context = Cratis.Chronicle.Kernel.Integration.for_Observer.when_replaying.and_an_earlier_replay_reports_a_timeout_during_removal.context;
using EventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using FailureKind = Cratis.Chronicle.Concepts.Observation.FailureKind;
using KernelChronicleBuilder = Cratis.Chronicle.Configuration.IChronicleBuilder;
using NamespaceName = Cratis.Chronicle.Concepts.EventStoreNamespaceName;
using ObserverType = Cratis.Chronicle.Concepts.Observation.ObserverType;
using ReplayJob = Cratis.Chronicle.Observation.Jobs.ReplayObserver;

namespace Cratis.Chronicle.Kernel.Integration.for_Observer.when_replaying;

[Collection(ReplayRemovalCollection.Name)]
public class and_an_earlier_replay_reports_a_timeout_during_removal(context context) : Given<context>(context)
{
    public class context(ReplayRemovalFixture fixture) : Specification<ReplayRemovalFixture>(fixture)
    {
        static readonly TimeSpan _bound = TimeSpan.FromSeconds(10);
        readonly RemovalCallback _callback = new();
        public bool Answered;

        public override bool AutoDiscoverArtifacts => false;

        protected override Action<KernelChronicleBuilder> GetStorageConfigurator(string mongoServer) => builder =>
        {
            builder.WithMongoDB($"mongodb://localhost:{MongoDBContainer.GetMappedPublicPort(27017)}/?directConnection=true", Constants.EventStore);
            builder.SiloBuilder.ConfigureServices(services => services.AddSingleton<IIncomingGrainCallFilter>(_callback));
        };

        async Task Because()
        {
            var key = new ObserverKey($"waiting-replay-{Guid.NewGuid():N}", EventStore.Name.Value, NamespaceName.Default, EventSequenceId.Log);
            var observer = GrainFactory.GetGrain<IObserver>(key);
            var job = JobId.New();
            _callback.Arm(job, observer);
            await observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero);
            await observer.Unsubscribe();
            (await observer.RequestReplay()).ShouldEqual(ReplayRequestOutcome.Pending);

            var saved = await Services.GetRequiredService<IStorage>().GetEventStore(key.EventStore).GetNamespace(key.Namespace).Jobs.Save(
                job,
                new JobStateWithLastHandledEvent
                {
                    Id = job,
                    Type = typeof(ReplayJob),
                    Status = JobStatus.Running,
                    Created = DateTimeOffset.UtcNow,
                    Progress = new() { TotalSteps = 1 },
                    Request = new ReplayObserverRequest(key, ObserverType.Projection, [EventType.Unknown])
                });
            saved.IsSuccess.ShouldBeTrue();

            await observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero).WaitAsync(_bound);
            await observer.CheckHealth().WaitAsync(_bound);
            await _callback.Answered.WaitAsync(_bound);
            Answered = true;
        }
    }

    [Fact] void should_answer_the_timeout_report_without_waiting_for_removal() => Context.Answered.ShouldBeTrue();

    sealed class RemovalCallback : IIncomingGrainCallFilter
    {
        readonly TaskCompletionSource _answered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        (JobId Job, IObserver Observer)? _target;

        public Task Answered => _answered.Task;

        public void Arm(JobId job, IObserver observer) => _target = (job, observer);

        public async Task Invoke(IIncomingGrainCallContext context)
        {
            if (_target is { } target &&
                context.InterfaceMethod.DeclaringType == typeof(IJobsManager) &&
                (context.InterfaceMethod.Name is nameof(IJobsManager.Stop) or nameof(IJobsManager.Delete)) &&
                context.Request.GetArgument(0) is JobId job && job == target.Job)
            {
                // The timeout comes from a step with its own call chain, not an Orleans reentrant callback.
                using var independentCall = RequestContext.SuppressCallChainReentrancy();
                await target.Observer.PartitionFailedWithDeliveryFence("earlier-partition", 0UL, ["Delivery timed out"], string.Empty, FailureKind.Timeout, new() { ReplayJobId = job });
                _answered.TrySetResult();
            }

            await context.Invoke();
        }
    }
}

[CollectionDefinition(Name)]
public class ReplayRemovalCollection : ICollectionFixture<ReplayRemovalFixture>
{
    public const string Name = "Chronicle Waiting Replay Removal";
}

public class ReplayRemovalFixture : ChronicleInProcessFixture;
