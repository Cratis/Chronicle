// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A join-only event cannot claim a keyed write it did not make.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_changes_only_join_other_rows<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    SinkClaimOutcome _outcome;
    bool _held;
    int _count;

    async Task Because()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 1, SinkWriteMode.Always);
        var changes = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changes.InitialState.Returns(new ExpandoObject());
        changes.Changes.Returns(new Change[] { new Joined(new ExpandoObject(), 1, "count", ArrayIndexers.NoIndexers, [new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("count", 1, 2)])]) });
        var claim = Claim();
        _outcome = (await _sink.ApplyChangesWithClaim(_key, changes, 10, SinkWriteMode.Always, claim)).Outcome;
        _held = await _sink.HasClaim(_key, claim);
        _count = await CurrentCount();
    }

    /// <summary>Verifies that the sink can apply the join.</summary>
    [Fact]
    public void should_apply_the_join() => _count.ShouldEqual(2);

    /// <summary>Verifies that the sink can report that no claim was stored.</summary>
    [Fact]
    public void should_report_that_no_claim_was_stored() => _outcome.ShouldEqual(SinkClaimOutcome.NotStored);

    /// <summary>Verifies that the sink can not record a keyed claim.</summary>
    [Fact]
    public void should_not_record_a_keyed_claim() => _held.ShouldBeFalse();
}
