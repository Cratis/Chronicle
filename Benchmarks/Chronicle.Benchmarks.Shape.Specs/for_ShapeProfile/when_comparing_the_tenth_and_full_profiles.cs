// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeProfile;

public class when_comparing_the_tenth_and_full_profiles : Specification
{
    ShapeProfile _tenth = null!;
    ShapeProfile _full = null!;
    ShapeProfile _tenthAgain = null!;

    void Because()
    {
        _tenth = ShapeProfiles.Load(ShapeProfiles.Tenth);
        _full = ShapeProfiles.Load(ShapeProfiles.Full);
        _tenthAgain = ShapeProfiles.Load(ShapeProfiles.Tenth);
    }

    [Fact] void should_keep_fourteen_namespaces_in_both() => new[] { _tenth.Namespaces, _full.Namespaces }.ShouldEqual<int>(14, 14);
    [Fact] void should_divide_every_artifact_count_by_ten() => Counts(_tenth).Zip(Counts(_full)).All(pair => Math.Abs((pair.First * 10) - pair.Second) < 10).ShouldBeTrue();
    [Fact] void should_divide_the_events_per_namespace_by_ten() => (_tenth.Events.PerNamespace * 10).ShouldEqual(_full.Events.PerNamespace);
    [Fact] void should_give_each_profile_its_own_hash() => _tenth.Hash.ShouldNotEqual(_full.Hash);
    [Fact] void should_give_the_same_hash_when_loaded_twice() => _tenth.Hash.ShouldEqual(_tenthAgain.Hash);

    static int[] Counts(ShapeProfile profile) =>
        [profile.EventTypes, profile.Constraints, profile.Reactors, profile.Reducers, profile.Projections, profile.ReadModels, profile.EventSourceTypes];
}
