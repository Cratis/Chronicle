// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// An event with a lower position must not remove the claim of a later event from the same partition.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_a_late_event_follows_a_newer_claim<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _late;
    SinkClaimOutcome _replayed;
    SinkClaimOutcome _redelivered;
    int _count;

    async Task Because()
    {
        // The positions differ in length, so comparing them as text gives the wrong order.
        var newer = Claim(sequence: 100);
        await Deliver(newer, 1);
        _late = (await Deliver(Claim(sequence: 99), 2)).Outcome;
        _replayed = (await Deliver(Claim(sequence: 98, epoch: new(Guid.NewGuid())), 3)).Outcome;
        _redelivered = (await Deliver(newer, 4)).Outcome;
        _count = await CurrentCount();
    }

    /// <summary>Verifies that the sink can store the late event.</summary>
    [Fact]
    public void should_store_the_late_event() => _late.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Verifies that the sink can store the replayed event.</summary>
    [Fact]
    public void should_store_the_replayed_event() => _replayed.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Verifies that the sink can recognize the newer event when it is redelivered.</summary>
    [Fact]
    public void should_recognize_the_redelivered_event() => _redelivered.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);

    /// <summary>Verifies that the sink can leave the row unchanged by the redelivery.</summary>
    [Fact]
    public void should_not_apply_the_redelivered_event_again() => _count.ShouldEqual(3);
}
