// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceDelivery.when_claiming;

public class with_a_large_history : given.a_queue
{
    readonly IOccurrencesStorage _substitute = Substitute.For<IOccurrencesStorage>();
    Occurrence[] _candidates;

    void Establish()
    {
        _queue = new(_substitute, _definitions, _trigger, new() { MaxAttempts = 3 }, _clock);
        var completed = new Occurrence(new("completed"), _trigger, OccurrenceKind.Application, "fingerprint", "{}", 1, _now, null, null, OccurrenceState.Completed, 1, 1, null, null, null, null);
        _candidates =
        [
            completed with { Id = new("first"), State = OccurrenceState.Leased, Attempts = 3, Epoch = 3, LeaseExpiry = _now.AddSeconds(-1), Owner = "lost" },
            completed with { Id = new("second"), State = OccurrenceState.Leased, Attempts = 4, Epoch = 4, LeaseExpiry = _now, Owner = "lost" }
        ];
        var history = Enumerable.Range(0, 1000).Select(index => completed with { Id = new($"completed-{index}") }).Concat(_candidates).ToArray();
        _substitute.GetForTrigger(_trigger).Returns(history);
        _substitute.GetExhaustedLeases(_trigger, _now, 3, OccurrenceDelivery.QuarantineCandidateLimit).Returns(_candidates);
        _substitute.Fail(Arg.Any<LeaseToken>(), Arg.Any<string>(), null).Returns(OccurrenceLeaseResult.Updated);
        _substitute.Claim(_trigger, "next", _now, TimeSpan.FromSeconds(1), 1, 1).Returns(Array.Empty<Occurrence>());
    }

    async Task Because() => await _queue.Claim("next", 1, 1);

    [Fact] async Task should_not_read_the_trigger_history() => await _substitute.DidNotReceive().GetForTrigger(Arg.Any<TriggerId>());
    [Fact] async Task should_read_candidates_bounded_by_the_limit() => await _substitute.Received(1).GetExhaustedLeases(_trigger, _now, 3, OccurrenceDelivery.QuarantineCandidateLimit);

    [Fact]
    async Task should_quarantine_each_candidate()
    {
        foreach (var candidate in _candidates)
        {
            await _substitute.Received(1).Fail(new(candidate.Id, candidate.Epoch), Arg.Any<string>(), null);
        }
    }
}
