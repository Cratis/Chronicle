// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeLoadPlan;

public class when_loading_uncapped : Specification
{
    [Theory]
    [InlineData("tenth", 1_060_000_000L)]
    [InlineData("full", 10_600_000_000L)]
    void should_require_confirmation_for_the_estimated_payload(string profile, long expectedBytes)
    {
        var plan = ShapeLoadPlan.For(ShapeProfiles.Load(profile), null, null);
        plan.Capped.ShouldBeFalse();
        plan.RequiresConfirmation.ShouldBeTrue();
        (Math.Abs(plan.EstimatedPayloadBytes - expectedBytes) <= expectedBytes * 0.05).ShouldBeTrue();
    }
}
