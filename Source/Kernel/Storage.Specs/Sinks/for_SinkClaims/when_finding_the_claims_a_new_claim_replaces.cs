// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Sinks.for_SinkClaims;

/// <summary>
/// A new claim replaces earlier events, and the same event from another epoch.
/// </summary>
public class when_finding_the_claims_a_new_claim_replaces : Specification
{
    static readonly ReplayEpoch _replay = new(Guid.Parse("5e8f7a52-0f5b-4a3c-9f0e-6d1f6e4f7c11"));
    IEnumerable<string> _stale;

    void Because() => _stale = SinkClaims.Stale(
        string.Concat(Token(99), Token(100), Token(100, _replay), Token(101), Token(101, _replay), Token(99, partition: "two")),
        Token(100)).ToArray();

    [Fact] void should_replace_only_the_earlier_event_and_the_other_epoch_of_the_same_event() => _stale.ShouldContainOnly(Token(99), Token(100, _replay));

    static string Token(ulong sequence, ReplayEpoch? epoch = null, string partition = "one") =>
        SinkClaims.Token(new(new("counter", "events"), partition, sequence, epoch, SinkClaimedWrite.Main));
}
