// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Generations.Enablement.for_GenerationLegacyWork;

/// <summary>
/// A requested replay that waits for a subscriber has no job yet. It blocks enablement visibly, on purpose (#7208).
/// </summary>
public class when_a_replay_is_waiting_for_a_subscriber : given.legacy_work
{
    void Establish() => _observers =
    [
        ObserverState.Empty with
        {
            Identifier = "projection",
            IsReplaying = true,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, null, new ClaimEpoch(1UL), 0UL, [])
        }
    ];

    async Task Because() => _blockers = await _reader.Inspect(new("orders"));

    [Fact] void should_report_it_as_contradictory() => _blockers.Single().Kind.ShouldEqual(GenerationInitializationBlockerKind.ContradictoryLegacyState);
}
