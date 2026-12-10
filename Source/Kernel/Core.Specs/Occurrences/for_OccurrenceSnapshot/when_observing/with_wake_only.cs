// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.when_observing;

public class with_wake_only : given.a_durable_snapshot
{
    IEnumerable<OccurrenceSnapshot> _snapshots;

    void Establish() => _occurrences.GetWakeState(_occurrence.Trigger, Arg.Any<DateTimeOffset>()).Returns(Task.FromResult(new OccurrenceWakeState(1, null)));

    async Task Because() => _snapshots = await OccurrenceSnapshot.ObserveOccurrences(_storeName, _namespace.Value, _occurrence.Trigger.Value, _storage, wakeOnly: true, limit: 1).FirstAsync().ToTask().WaitAsync(TimeSpan.FromSeconds(10));

    [Fact] void should_emit_a_wake_without_rows() => _snapshots.ShouldBeEmpty();
    [Fact] void should_not_read_the_history() => _occurrences.DidNotReceive().GetForTrigger(Arg.Any<TriggerId>());
    [Fact] void should_not_read_receipts() => ((IEffectReceiptStorage)_sequence).DidNotReceive().GetEffectReceiptsForOccurrences(Arg.Any<IEnumerable<OccurrenceId>>());
}
