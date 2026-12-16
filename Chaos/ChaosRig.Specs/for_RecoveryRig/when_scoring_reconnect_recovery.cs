// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Chaos.for_RecoveryRig.given;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig;

/// <summary>Reconnect requires the original cohort and reports silo death independently.</summary>
public class when_scoring_reconnect_recovery : Specification
{
    [Theory]
    [InlineData(false, false, RecoveryStatus.Recovered)]
    [InlineData(true, false, RecoveryStatus.Recovered)]
    [InlineData(false, true, RecoveryStatus.Violation)]
    async Task should_require_the_original_workers_to_resume(bool siloDied, bool replaced, RecoveryStatus expected)
    {
        var @case = new RecoveryCaseFixture { SiloDeclaredDead = siloDied, ReplaceProcess = replaced };

        var result = await @case.Create().Reconnect(CancellationToken.None);

        result.Status.ShouldEqual(expected);
        if (!replaced) result.SiloDeclaredDead.ShouldEqual(siloDied);
        @case.Operations.Take(3).ShouldEqual(["load", "pause", "resume"]);
    }
}
