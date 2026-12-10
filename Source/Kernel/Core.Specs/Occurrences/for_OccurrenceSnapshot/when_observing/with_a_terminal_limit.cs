// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.when_observing;

public class with_a_terminal_limit : given.a_trigger_with_history
{
    IEnumerable<OccurrenceSnapshot> _snapshots;

    async Task Because() => _snapshots = await OccurrenceSnapshot.ObserveOccurrences(_storeName, _namespace.Value, _occurrence.Trigger.Value, _storage, limit: 1).FirstAsync().ToTask().WaitAsync(TimeSpan.FromSeconds(10));

    [Fact] void should_include_both_live_rows_and_only_the_newest_terminal_row() => _snapshots.Select(snapshot => snapshot.Id).ShouldContainOnly(_occurrence.Id.Value, _pendingId.Value, _newestId.Value);
    [Fact] void should_include_receipts_for_the_rows_in_the_window() => _snapshots.All(snapshot => snapshot.Receipts.Single().Receipt.Id == $"receipt-{snapshot.Id}").ShouldBeTrue();
    [Fact] void should_not_fetch_receipts_for_excluded_rows() => ((IEffectReceiptStorage)_sequence).DidNotReceive().GetEffectReceiptsForOccurrences(Arg.Is<IEnumerable<OccurrenceId>>(ids => ids.Contains(_oldestId)));
}
