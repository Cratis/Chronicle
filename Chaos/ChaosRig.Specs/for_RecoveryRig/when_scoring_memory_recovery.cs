// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Chaos.for_RecoveryRig.given;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig;

/// <summary>Memory recovery needs verified limits, continuous kernel history and the complete marker set.</summary>
public class when_scoring_memory_recovery : Specification
{
    [Theory]
    [InlineData(null, false, false, RecoveryStatus.Recovered)]
    [InlineData(RecoveryKernel.First, false, false, RecoveryStatus.Incomplete)]
    [InlineData(RecoveryKernel.Second, false, false, RecoveryStatus.Incomplete)]
    [InlineData(null, true, false, RecoveryStatus.Violation)]
    [InlineData(null, false, true, RecoveryStatus.Incomplete)]
    async Task should_only_recover_with_limits_no_oom_and_every_marker(RecoveryKernel? missingLimit, bool oom, bool missing, RecoveryStatus expected)
    {
        var @case = new RecoveryCaseFixture { MissingLimit = missingLimit, OomDuringLoad = oom, MissingMarker = missing };

        var result = await @case.Create().Memory(CancellationToken.None);

        result.Status.ShouldEqual(expected);
        @case.Operations.Contains("load", StringComparer.Ordinal).ShouldEqual(missingLimit is null);
    }
}
