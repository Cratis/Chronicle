// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A single release must let an event write to all affected rows again.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_event_claims_several_rows<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome[] _retried;

    async Task Because()
    {
        var claim = Claim();
        Key[] keys = [_key, new("counter-2", ArrayIndexers.NoIndexers)];
        foreach (var key in keys)
        {
            await _sink.ApplyChangesWithClaim(key, ChangesetSettingCountTo(1), claim.SequenceNumber, SinkWriteMode.Always, claim);
        }

        await _sink.ReleaseClaims(keys, [claim]);
        var outcomes = new List<SinkClaimOutcome>();
        foreach (var key in keys)
        {
            var result = await _sink.ApplyChangesWithClaim(key, ChangesetSettingCountTo(2), claim.SequenceNumber, SinkWriteMode.Always, claim);
            outcomes.Add(result.Outcome);
        }

        _retried = outcomes.ToArray();
    }

    /// <summary>Verifies that the sink can allow both rows to be written again.</summary>
    [Fact]
    public void should_allow_both_rows_to_be_written_again() => _retried.ShouldEqual(new[] { SinkClaimOutcome.Stored, SinkClaimOutcome.Stored });
}
