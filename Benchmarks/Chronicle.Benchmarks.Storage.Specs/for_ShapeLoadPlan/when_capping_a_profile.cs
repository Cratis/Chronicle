// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeLoadPlan;

public class when_capping_a_profile : Specification
{
    ShapeLoadPlan _plan = default!;

    void Because() => _plan = ShapeLoadPlan.For(ShapeProfiles.Load("tenth"), 2, 2000);

    [Fact] void should_take_the_first_two_catalog_namespaces_in_order() => _plan.NamespaceIndexes.SequenceEqual([0, 1]).ShouldBeTrue();
    [Fact] void should_load_four_thousand_events() => _plan.TotalEvents.ShouldEqual(4000L);
    [Fact] void should_mark_the_plan_as_capped() => _plan.Capped.ShouldBeTrue();
    [Fact] void should_not_require_confirmation() => _plan.RequiresConfirmation.ShouldBeFalse();
    [Fact] void should_estimate_thirty_megabytes_of_payload() => (_plan.EstimatedPayloadBytes is >= 28_500_000 and <= 31_500_000).ShouldBeTrue();
}
