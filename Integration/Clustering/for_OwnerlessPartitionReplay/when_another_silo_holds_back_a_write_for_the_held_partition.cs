// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;

using Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.given;
using Cratis.Chronicle.Reducers;
using context = Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.when_another_silo_holds_back_a_write_for_the_held_partition.context;
using KernelKey = KernelConcepts::Cratis.Chronicle.Concepts.Keys.Key;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

/// <summary>
/// Shows that settling reaches a write held back on another silo. The write is put straight into that silo's sink; this is not a second observer.
/// </summary>
/// <param name="_context">The context holding the outcome.</param>
[Collection(OwnerlessReplayCollection.Name)]
public class when_another_silo_holds_back_a_write_for_the_held_partition(context _context)
    : IClassFixture<context>
{
    public class context(OwnerlessReplayFixture fixture) : IAsyncLifetime
    {
        const string Source = "held-behind-a-pending-write";

        public IEnumerable<int> Delivered { get; private set; } = [];
        public PendingWriteReadModel ReadModel { get; private set; } = default!;

        public async ValueTask InitializeAsync()
        {
            KernelKey partition = Source;
            var eventStore = fixture.ClientEventStore;
            var reducer = eventStore.Reducers.GetHandlerFor<PendingWriteReducer>();
            await reducer.WaitTillActive(a_held_partition.Timeout);

            var last = default(EventSequences.AppendResult)!;
            for (var sequence = 1; sequence <= 3; sequence++)
            {
                last = await eventStore.EventLog.Append(Source, new OwnerlessEvent(sequence));
            }

            await reducer.WaitTillReachesEventSequenceNumber(last.SequenceNumber, a_held_partition.Timeout);

            // The row on disk stops at event 3. The write for event 4 sits in the window of the silo not running the observer.
            var sink = await a_held_partition.SinkOn<PendingWriteReducer>(fixture.SiloServices);
            await a_held_partition.BufferCount(sink, partition, 4, last.SequenceNumber.Value + 1);
            await a_held_partition.Hold<PendingWriteReducer>(fixture, partition, last.SequenceNumber.Value + 1);

            await eventStore.EventLog.Append(Source, new OwnerlessEvent(4));
            await eventStore.EventLog.Append(Source, new OwnerlessEvent(5));

            var observer = a_held_partition.Observer<PendingWriteReducer>(fixture);
            await ReadinessWait.Until(
                () => a_held_partition.IsHeld<PendingWriteReducer>(fixture, partition),
                held => !held,
                a_held_partition.Timeout);

            // The repair must make the pending write durable without closing this fixture-owned window.
            // Check before closing it so the fixture cannot fix a missing settle itself.
            var settled = await eventStore.ReadModels.GetInstanceById<PendingWriteReadModel>(Source);
            settled.Count.ShouldBeGreaterThan(3);
            (await sink.EndBulk()).ShouldBeEmpty();

            await observer.TryStartRecoverJobForFailedPartition(partition);
            await ReadinessWait.Until(() => Task.FromResult(OwnerlessDeliveries.For(Source).Contains(5)), _ => _, a_held_partition.Timeout);
            await ReadinessWait.Until(observer.HasFailedPartitions, failed => !failed, a_held_partition.Timeout);

            Delivered = OwnerlessDeliveries.For(Source);
            ReadModel = await eventStore.ReadModels.GetInstanceById<PendingWriteReadModel>(Source);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact] void should_rebuild_the_partition_from_its_first_event() => _context.Delivered.ShouldEqual([1, 2, 3, 1, 2, 3, 4, 5]);
    [Fact] void should_end_with_every_event_folded_once() => _context.ReadModel.Count.ShouldEqual(5);
}
