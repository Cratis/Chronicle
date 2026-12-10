// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;
using InMemoryOccurrences = Cratis.Chronicle.Storage.InMemory.Occurrences.OccurrencesStorage;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceSnapshot.given;

public class a_trigger_with_history : a_durable_snapshot
{
    protected readonly OccurrenceId _pendingId = new("pending");
    protected readonly OccurrenceId _newestId = new("newest-terminal");
    protected readonly OccurrenceId _oldestId = new("oldest-terminal");

    async Task Establish()
    {
        var occurrences = new InMemoryOccurrences();
        _tenant.Occurrences.Returns(occurrences);
        await occurrences.Record(_occurrence);
        await occurrences.Record(_occurrence with { Id = _pendingId, State = OccurrenceState.Pending });
        await occurrences.Record(_occurrence with { Id = _oldestId, State = OccurrenceState.Completed });
        await occurrences.Record(_occurrence with { Id = _newestId, State = OccurrenceState.Quarantined, RecordedAt = _occurrence.RecordedAt.AddMinutes(1) });
        ((IEffectReceiptStorage)_sequence).GetEffectReceiptsForOccurrences(Arg.Any<IEnumerable<OccurrenceId>>()).Returns(call =>
            Task.FromResult(call.Arg<IEnumerable<OccurrenceId>>().Select(id => new Storage.Occurrences.EffectReceipt(
                $"receipt-{id.Value}", new(id, 6), EffectOutcome.NoEvents, null, null, null, [], null, DateTimeOffset.UnixEpoch))));
    }
}
