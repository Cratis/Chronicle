// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A sink that predates claims uses the ordinary write and preserves the immediate option.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_the_sink_does_not_support_claims : Specification
{
    /// <summary>
    /// Applying a claim does not require changes to an existing sink implementation.
    /// </summary>
    /// <param name="immediately">Whether the delivery requests an immediate write.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_apply_the_write_without_recording_a_claim(bool immediately)
    {
        var sink = new LegacySink();
        var claim = new SinkWriteClaim(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
        ISink legacy = sink;
        var result = await legacy.ApplyChangesWithClaim("row", Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>(), 1, SinkWriteMode.Always, claim, immediately);

        sink.Written.ShouldBeTrue();
        sink.Immediate.ShouldEqual(immediately);
        result.Outcome.ShouldEqual(SinkClaimOutcome.NotStored);
        (await legacy.HasClaim("row", claim)).ShouldBeFalse();
    }

    sealed class LegacySink : for_ISink.given.a_legacy_sink, ISink
    {
        internal bool Written { get; private set; }

        internal bool Immediate { get; private set; }

        Task<SinkWriteResult> ISink.ApplyChangesWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
        {
            Written = true;
            return Task.FromResult(SinkWriteResult.Applied([]));
        }

        Task<SinkWriteResult> ISink.ApplyChangesImmediatelyWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
        {
            Written = true;
            Immediate = true;
            return Task.FromResult(SinkWriteResult.Applied([]));
        }
    }
}
