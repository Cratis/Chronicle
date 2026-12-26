// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A new replay must not match a live claim for the same event.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_event_is_replayed_in_a_new_epoch<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _replayed;
    int _count;

    async Task Because()
    {
        await Deliver(Claim(), 1);
        _replayed = (await Deliver(Claim(epoch: new(Guid.NewGuid())), 2)).Outcome;
        _count = await CurrentCount();
    }

    /// <summary>Verifies that the sink can accept the new epoch.</summary>
    [Fact]
    public void should_accept_the_new_epoch() => _replayed.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Verifies that the sink can apply the replayed value.</summary>
    [Fact]
    public void should_apply_the_replayed_value() => _count.ShouldEqual(2);
}
