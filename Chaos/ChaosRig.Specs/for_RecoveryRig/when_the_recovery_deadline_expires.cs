// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Chaos.for_RecoveryRig.given;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig;

/// <summary>An expired case never reports a recovered result or raises a timeout.</summary>
public class when_the_recovery_deadline_expires : Specification
{
    RecoveryResult _result = null!;

    async Task Because() => _result = await new RecoveryCaseFixture { HungInspection = true }
        .Create(TimeSpan.FromMilliseconds(30)).Memory(CancellationToken.None);

    [Fact] void should_be_incomplete() => _result.Status.ShouldEqual(RecoveryStatus.Incomplete);
}
