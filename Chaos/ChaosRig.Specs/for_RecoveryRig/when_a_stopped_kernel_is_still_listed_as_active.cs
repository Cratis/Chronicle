// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Chaos.for_RecoveryRig.given;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig;

/// <summary>A kernel can stop after projecting a marker while its membership row is still active.</summary>
public class when_a_stopped_kernel_is_still_listed_as_active : Specification
{
    readonly RecoveryCaseFixture _case = new() { FirstStopsAfterMarker = true };
    RecoveryResult _result = null!;

    async Task Because() => _result = await _case.Create().Memory(CancellationToken.None);

    [Fact] void should_report_a_violation() => _result.Status.ShouldEqual(RecoveryStatus.Violation);
}
