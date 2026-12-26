// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// Main and parent writes from one delivery must be independent.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_event_also_writes_the_parent<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _parent;
    bool _mainHeld;
    int _count;

    async Task Because()
    {
        await Deliver(Claim(), 1);
        _parent = (await Deliver(Claim(write: SinkClaimedWrite.Parent), 2)).Outcome;
        _mainHeld = await _sink.HasClaim(_key, Claim());
        _count = await CurrentCount();
    }

    /// <summary>Verifies that the sink can record the parent write.</summary>
    [Fact]
    public void should_record_the_parent_write() => _parent.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Verifies that the sink can keep the main claim.</summary>
    [Fact]
    public void should_keep_the_main_claim() => _mainHeld.ShouldBeTrue();

    /// <summary>Verifies that the sink can apply the parent changes.</summary>
    [Fact]
    public void should_apply_the_parent_changes() => _count.ShouldEqual(2);
}
