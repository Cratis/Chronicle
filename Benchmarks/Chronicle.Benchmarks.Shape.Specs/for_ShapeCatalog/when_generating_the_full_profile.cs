// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeCatalog;

public class when_generating_the_full_profile : Specification
{
    ShapeProfile _profile = null!;
    ShapeCatalog _catalog = null!;

    void Establish() => _profile = ShapeProfiles.Load(ShapeProfiles.Full);
    void Because() => _catalog = ShapeCatalog.Generate(_profile);

    [Fact] void should_have_1800_event_types() => _catalog.EventTypes.Length.ShouldEqual(1800);
    [Fact] void should_have_82_constraints() => _catalog.Constraints.Length.ShouldEqual(82);
    [Fact] void should_have_267_reactors() => _catalog.Reactors.Length.ShouldEqual(267);
    [Fact] void should_have_170_reducers() => _catalog.Reducers.Length.ShouldEqual(170);
    [Fact] void should_have_447_projections() => _catalog.Projections.Length.ShouldEqual(447);
    [Fact] void should_have_617_read_models() => _catalog.ReadModels.Length.ShouldEqual(617);
    [Fact] void should_count_12376_observers() => _catalog.TotalObservers.ShouldEqual(12376);
}
