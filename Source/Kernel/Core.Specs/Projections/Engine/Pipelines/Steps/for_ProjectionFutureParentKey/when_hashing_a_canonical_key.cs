// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ProjectionFutureParentKey;

public class when_hashing_a_canonical_key : Specification
{
    [Fact] public void should_leave_a_fallback_key_unhashed() => ProjectionFutureParentKeyHash.Compute("parents", null).ShouldBeNull();

    [Fact]
    public void should_preserve_the_boundary_between_path_and_key()
    {
        var hash = ProjectionFutureParentKeyHash.Compute("parents", "é1");
        hash.ShouldNotBeNull();
        hash.Length.ShouldEqual(64);
        ProjectionFutureParentKeyHash.Compute("parents", "é1").ShouldEqual(hash);
        ProjectionFutureParentKeyHash.Compute("parentsé", "1").ShouldNotEqual(hash);
    }
}
