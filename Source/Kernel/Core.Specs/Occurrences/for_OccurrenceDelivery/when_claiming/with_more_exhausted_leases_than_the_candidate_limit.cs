// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceDelivery.when_claiming;

public class with_more_exhausted_leases_than_the_candidate_limit : given.a_queue
{
    const int OccurrenceCount = OccurrenceDelivery.QuarantineCandidateLimit + 1;
    IEnumerable<Occurrence> _result;

    async Task Establish()
    {
        _queue = new(_storage, _definitions, _trigger, new() { MaxAttempts = 1, MaxInFlight = OccurrenceCount }, _clock);
        for (var index = 0; index < OccurrenceCount; index++)
        {
            await _queue.Record($"expiry-{index}", "{\"value\":1}", OccurrenceKind.Application);
        }

        await _queue.Claim("lost", 1, OccurrenceCount);
        _clock.Now = _now.AddSeconds(2);
    }

    async Task Because() => _result = await _queue.Claim("next", 1, OccurrenceCount);

    [Fact] void should_not_start_an_extra_attempt() => _result.ShouldBeEmpty();
    [Fact] async Task should_quarantine_every_exhausted_occurrence() => (await _storage.GetForTrigger(_trigger)).Count(occurrence => occurrence.State == OccurrenceState.Quarantined && occurrence.Attempts == 1).ShouldEqual(OccurrenceCount);
}
