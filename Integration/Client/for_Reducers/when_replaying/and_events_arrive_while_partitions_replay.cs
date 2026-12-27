// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Reducers;
using context = Cratis.Chronicle.Integration.for_Reducers.when_replaying.and_events_arrive_while_partitions_replay.context;

namespace Cratis.Chronicle.Integration.for_Reducers.when_replaying;

/// <summary>
/// One partition gets an event after its replay step has ended, and the partitions that have not been read yet get one
/// each after that. If their steps read those later events, the observer moves past the first one and never counts it.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_events_arrive_while_partitions_replay(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : Specification<ChronicleFixture>(chronicleFixture)
    {
        /// <summary>
        /// More partitions than a replay has active steps for, so some have not started while the others are held.
        /// </summary>
        const int PartitionCount = 40;

        public GatedCountingReducer Reducer = new();
        public int CountOfReplayedPartition;
        public IEnumerable<EventSourceId> UnreadPartitions = [];
        public IEnumerable<int> CountsOfUnreadPartitions = [];
        public IEnumerable<int> CountsOfHeldPartitions = [];

        public override IEnumerable<Type> EventTypes => [typeof(ReplayNumberAdded)];
        public override IEnumerable<Type> Reducers => [typeof(GatedCountingReducer)];

        static IEnumerable<EventSourceId> Partitions => Enumerable.Range(0, PartitionCount).Select(partition => (EventSourceId)$"partition-{partition:00}");

        protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(Reducer);

        async Task Establish()
        {
            var reducer = EventStore.Reducers.GetHandlerFor<GatedCountingReducer>();
            await reducer.WaitTillSubscribed();

            var last = EventSequenceNumber.First;
            foreach (var partition in Partitions)
            {
                last = (await EventStore.EventLog.Append(partition, new ReplayNumberAdded(1))).SequenceNumber;
            }

            await reducer.WaitTillReachesEventSequenceNumber(last);
        }

        async Task Because()
        {
            var timeout = TimeSpanFactory.FromSeconds(30);
            var reducer = EventStore.Reducers.GetHandlerFor<GatedCountingReducer>();
            var last = EventSequenceNumber.First;
            JobId jobId;
            Reducer.Close();
            try
            {
                jobId = await EventStore.Reducers.Replay<GatedCountingReducer>();
                await Reducer.WaitTillHolding(timeout);

                // The step of the partition that was let through has ended once the replay job has counted it.
                await ReadinessWait.Until(
                    () => EventStore.Jobs.GetJobs(),
                    jobs => jobs.Any(job => job.Progress is { TotalSteps: PartitionCount, SuccessfulSteps: 1 }),
                    timeout);

                UnreadPartitions = Partitions.Where(partition => !Reducer.HasReached(partition)).ToArray();
                await EventStore.EventLog.Append(Reducer.LetThrough!, new ReplayNumberAdded(2));
                foreach (var partition in UnreadPartitions)
                {
                    last = (await EventStore.EventLog.Append(partition, new ReplayNumberAdded(2))).SequenceNumber;
                }
            }
            finally
            {
                Reducer.Open();
            }

            await EventStore.WaitTillReplayed(jobId);
            await reducer.WaitTillReachesEventSequenceNumber(last);

            CountOfReplayedPartition = await CountOf(Reducer.LetThrough!);
            CountsOfUnreadPartitions = await CountsOf(UnreadPartitions);
            CountsOfHeldPartitions = await CountsOf(Partitions.Except(UnreadPartitions).Where(partition => partition != Reducer.LetThrough));
        }

        async Task<int> CountOf(EventSourceId partition) => (await EventStore.ReadModels.GetInstanceById<ReplayedCount>(partition.Value)).Count;

        async Task<IEnumerable<int>> CountsOf(IEnumerable<EventSourceId> partitions)
        {
            var counts = new List<int>();
            foreach (var partition in partitions)
            {
                counts.Add(await CountOf(partition));
            }

            return counts;
        }
    }

    [Fact] void should_have_partitions_that_were_not_read_yet() => Context.UnreadPartitions.ShouldNotBeEmpty();
    [Fact] void should_count_the_event_for_the_partition_whose_step_had_ended() => Context.CountOfReplayedPartition.ShouldEqual(2);
    [Fact] void should_count_the_events_for_the_partitions_not_read_yet_once() => Context.CountsOfUnreadPartitions.All(count => count == 2).ShouldBeTrue();
    [Fact] void should_count_the_partitions_without_a_new_event_once() => Context.CountsOfHeldPartitions.All(count => count == 1).ShouldBeTrue();
}
