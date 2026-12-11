// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeEvents;

public class when_generating_with_another_seed : Specification
{
    ShapeProfile _profile = null!;
    ShapeCatalog _firstCatalog = null!;
    ShapeCatalog _otherCatalog = null!;
    string _firstDigest = null!;
    string _sameSeedDigest = null!;
    string _otherSeedDigest = null!;

    void Establish() => _profile = ShapeProfiles.Load(ShapeProfiles.Tenth);

    void Because()
    {
        _firstCatalog = ShapeCatalog.Generate(_profile);
        _otherCatalog = ShapeCatalog.Generate(_profile);
        _firstDigest = Digest(_firstCatalog, ShapeEvents.DefaultSeed);
        _sameSeedDigest = Digest(_otherCatalog, ShapeEvents.DefaultSeed);
        _otherSeedDigest = Digest(_otherCatalog, 2);
    }

    [Fact] void should_generate_identical_events_for_the_same_seed() => _firstDigest.ShouldEqual(_sameSeedDigest);
    [Fact] void should_change_the_events_for_another_seed() => _firstDigest.ShouldNotEqual(_otherSeedDigest);
    [Fact] void should_keep_the_definitions() => _firstCatalog.Digest.ShouldEqual(_otherCatalog.Digest);

    static string Digest(ShapeCatalog catalog, ulong seed) => ShapeDigest.Of(new ShapeEvents(catalog, seed).ForNamespace(0).Take(2_000));
}
