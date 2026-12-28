// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// Releasing one partition must not release another partition on the same row.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_one_partitions_claim_is_released<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _released;
    SinkClaimOutcome _retained;
    int _count;

    async Task Because()
    {
        var first = Claim();
        var second = Claim("two", 11);
        await Deliver(first, 1);
        await Deliver(second, 2);
        await _sink.ReleaseClaims([_key], [first]);
        _released = (await Deliver(first, 3)).Outcome;
        _retained = (await Deliver(second, 4)).Outcome;
        _count = await CurrentCount();
    }

    /// <summary>Verifies that the sink can apply the released delivery.</summary>
    [Fact]
    public void should_apply_the_released_delivery() => _released.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Verifies that the sink can skip the other delivery.</summary>
    [Fact]
    public void should_skip_the_other_delivery() => _retained.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);

    /// <summary>Verifies that the sink can keep the value of the released delivery.</summary>
    [Fact]
    public void should_keep_the_value_of_the_released_delivery() => _count.ShouldEqual(3);
}
