// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// An already claimed write must not update the counter again.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_event_is_redelivered<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _first;
    SinkClaimOutcome _retry;
    bool _held;
    int _count;

    async Task Because()
    {
        _first = (await Deliver(Claim(), 1)).Outcome;
        _retry = (await Deliver(Claim(), 2)).Outcome;
        _held = await _sink.HasClaim(_key, Claim());
        _count = await CurrentCount();
    }

    [Fact] void should_record_the_first_delivery() => _first.ShouldEqual(SinkClaimOutcome.Stored);
    [Fact] void should_skip_the_retry() => _retry.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    [Fact] void should_keep_the_claim() => _held.ShouldBeTrue();
    [Fact] void should_keep_the_original_value() => _count.ShouldEqual(1);
}
