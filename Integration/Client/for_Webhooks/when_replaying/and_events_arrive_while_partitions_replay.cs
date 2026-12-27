// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Webhooks;
using context = Cratis.Chronicle.Integration.for_Webhooks.when_replaying.and_events_arrive_while_partitions_replay.context;

namespace Cratis.Chronicle.Integration.for_Webhooks.when_replaying;

/// <summary>
/// A webhook is replayed with one step per partition. One partition gets an event after its step has ended, and the
/// partitions that have not been read yet get one each after that. If their steps read those later events, the observer
/// moves past the first one and never delivers it.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_events_arrive_while_partitions_replay(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.webhook_states_after_registering(fixture)
    {
        /// <summary>
        /// More partitions than a replay has active steps for, so some have not started while the others are held.
        /// </summary>
        const int PartitionCount = 40;

        readonly GatedWebhookReceiver _receiver = new();
        readonly Uri _target = new($"http://replayed-webhook-{Guid.NewGuid():N}.test/webhooks");
        readonly WebhookId _id = $"replayed-webhook-{Guid.NewGuid():N}";
        readonly Dictionary<EventSourceId, List<ulong>> _appended = [];
        IDisposable? _receiverLease;

        public IEnumerable<EventSourceId> UnreadPartitions = [];
        public IEnumerable<ulong> AppendedToLetThrough = [];
        public IEnumerable<ulong> DeliveredToLetThrough = [];
        public IEnumerable<EventSourceId> OthersNotDeliveredOnceInOrder = [];

        static IEnumerable<EventSourceId> Partitions => Enumerable.Range(0, PartitionCount).Select(partition => (EventSourceId)$"partition-{partition:00}");

        IObservers Observers => ((IChronicleServicesAccessor)EventStore.Connection).Services.Observers;

        protected override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
            _receiverLease ??= given.TestHttpClientFactory.Instance.Register(_target, _receiver);
        }

        protected override async Task OnDisposeAsync()
        {
            DisposeGatedReceiver();
            await base.OnDisposeAsync();
        }

        public override void Dispose()
        {
            DisposeGatedReceiver();
            base.Dispose();
        }

        async Task Establish()
        {
            await Register((_id, _target.AbsoluteUri, builder => builder.WithEventType<SomeEvent>()));

            var last = 0UL;
            foreach (var partition in Partitions)
            {
                last = await Append(partition, 1);
            }

            await WaitTillHandled(last);
        }

        async Task Because()
        {
            var timeout = TimeSpanFactory.FromSeconds(30);
            var last = 0UL;
            JobId jobId;
            _receiver.Close();
            try
            {
                var replay = await Observers.Replay(new()
                {
                    EventStore = EventStore.Name,
                    Namespace = EventStore.Namespace,
                    EventSequenceId = EventSequenceId.Log,
                    ObserverId = _id
                });
                jobId = new(Guid.Parse(replay.JobId));
                await _receiver.WaitTillHolding(timeout);

                // The step of the partition that was let through has ended once the replay job has counted it.
                await ReadinessWait.Until(
                    () => EventStore.Jobs.GetJobs(),
                    jobs => jobs.Any(job => job.Progress is { TotalSteps: PartitionCount, SuccessfulSteps: 1 }),
                    timeout);

                UnreadPartitions = Partitions.Where(partition => _receiver.DeliveriesFor(partition).Count == 0).ToArray();
                last = await Append(_receiver.LetThrough!, 2);
                foreach (var partition in UnreadPartitions)
                {
                    last = await Append(partition, 2);
                }
            }
            finally
            {
                _receiver.Open();
            }

            await EventStore.WaitTillReplayed(jobId);
            await WaitTillHandled(last);

            AppendedToLetThrough = _appended[_receiver.LetThrough!];
            DeliveredToLetThrough = _receiver.DeliveriesFor(_receiver.LetThrough!);
            OthersNotDeliveredOnceInOrder = Partitions
                .Where(partition => partition != _receiver.LetThrough && !_receiver.DeliveriesFor(partition).SequenceEqual(_appended[partition]))
                .ToArray();
        }

        async Task<ulong> Append(EventSourceId partition, int number)
        {
            var sequenceNumber = (await EventStore.EventLog.Append(partition, new SomeEvent(number))).SequenceNumber.Value;
            if (!_appended.TryGetValue(partition, out var appended))
            {
                _appended[partition] = appended = [];
            }

            appended.Add(sequenceNumber);
            return sequenceNumber;
        }

        Task WaitTillHandled(ulong sequenceNumber) =>
            ReadinessWait.Until(
                () => Observers.GetObservers(new() { EventStore = EventStore.Name, Namespace = EventStore.Namespace }),
                observers => observers.Any(observer =>
                    observer.Id == _id.Value &&
                    observer.RunningState == ObserverRunningState.Active &&
                    observer.LastHandledEventSequenceNumber == sequenceNumber),
                TimeSpanFactory.FromSeconds(30));

        void DisposeGatedReceiver()
        {
            _receiverLease?.Dispose();
            _receiver.Dispose();
        }
    }

    [Fact] void should_have_partitions_that_were_not_read_yet() => Context.UnreadPartitions.ShouldNotBeEmpty();
    [Fact] void should_deliver_the_event_for_the_partition_whose_step_had_ended() => Context.DeliveredToLetThrough.ShouldEqual(Context.AppendedToLetThrough);
    [Fact] void should_deliver_every_event_of_the_other_partitions_once() => Context.OthersNotDeliveredOnceInOrder.ShouldBeEmpty();
}
