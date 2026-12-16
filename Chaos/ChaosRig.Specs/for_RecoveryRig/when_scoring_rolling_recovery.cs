// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Chaos.for_RecoveryRig.given;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig;

/// <summary>Rolling recovery only advances after a fresh marker and the exact lifecycle transition.</summary>
public class when_scoring_rolling_recovery : Specification
{
    [Theory]
    [InlineData(0, false, RecoveryStatus.Recovered)]
    [InlineData(1, false, RecoveryStatus.Violation)]
    [InlineData(0, true, RecoveryStatus.Incomplete)]
    async Task should_only_restart_b_after_proving_the_first_fence(int extraStarts, bool missingMarker, RecoveryStatus expected)
    {
        var @case = new RecoveryCaseFixture { ExtraStarts = extraStarts, MissingFirstFence = missingMarker };

        var result = await @case.Create().RollingRestart(CancellationToken.None);

        result.Status.ShouldEqual(expected);
        var operations = @case.Operations;
        operations[1].ShouldEqual("restart-a");
        if (expected == RecoveryStatus.Recovered)
        {
            operations[3].ShouldEqual("restart-b");
            Guid.Parse(operations[2]).ShouldNotEqual(Guid.Parse(operations[4]));
        }
        else
        {
            operations.Contains("restart-b", StringComparer.Ordinal).ShouldBeFalse();
        }
        if (missingMarker) @case.FirstMarkerReads.ShouldEqual(60);
    }
}
