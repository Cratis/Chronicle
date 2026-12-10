// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.when_observing;

public class without_a_limit : given.a_trigger_with_history
{
    IEnumerable<OccurrenceSnapshot> _snapshots;

    async Task Because() => _snapshots = await OccurrenceSnapshot.ObserveOccurrences(_storeName, _namespace.Value, _occurrence.Trigger.Value, _storage).FirstAsync().ToTask().WaitAsync(TimeSpan.FromSeconds(10));

    [Fact] void should_include_all_rows() => _snapshots.Select(snapshot => snapshot.Id).ShouldContainOnly(_occurrence.Id.Value, _pendingId.Value, _oldestId.Value, _newestId.Value);
    [Fact] void should_include_receipts_for_all_rows() => _snapshots.All(snapshot => snapshot.Receipts.Single().Receipt.Id == $"receipt-{snapshot.Id}").ShouldBeTrue();
}
