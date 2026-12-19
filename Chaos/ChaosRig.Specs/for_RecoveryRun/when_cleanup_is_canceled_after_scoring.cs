// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRun;

/// <summary>Cancellation during disposal must not mask an already-proven violation.</summary>
public class when_cleanup_is_canceled_after_scoring : Specification
{
    [Theory]
    [InlineData(RecoveryStatus.Violation, RecoveryStatus.Violation)]
    [InlineData(RecoveryStatus.Recovered, RecoveryStatus.Incomplete)]
    async Task should_preserve_only_a_proven_violation(RecoveryStatus scored, RecoveryStatus expected)
    {
        using var cancellation = new CancellationTokenSource();

        var result = await RecoveryRun.RunCase(
            TimeSpan.FromMinutes(1),
            async (recordScore, caseCancellation) =>
            {
                await using var cleanup = new CancelOnDisposal(cancellation, caseCancellation);
                recordScore(new(scored, "Scored before cleanup."));
            },
            cancellation.Token);

        result.Status.ShouldEqual(expected);
    }

    sealed class CancelOnDisposal(CancellationTokenSource cancellation, CancellationToken caseCancellation) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await cancellation.CancelAsync();
            caseCancellation.ThrowIfCancellationRequested();
        }
    }
}
