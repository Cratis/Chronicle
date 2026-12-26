// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases.for_ClusterReleases.given;

namespace Cratis.Chronicle.Releases.for_PostgreSqlDateTimeColumnFloor;

[PerFactSpecificationLifecycle]
public class when_checking_the_floor : a_cluster_manifest
{
    [Theory]
    [InlineData("19.276.5", false)]
    [InlineData("19.276.6-0", true)]
    [InlineData("19.276.7", true)]
    [InlineData("1.0.0", true)]
    [InlineData(null, false)]
    public void should_allow_new_column_types_only_when_the_cluster_can_read_them(string? otherRelease, bool reached)
    {
        Set(_local, "19.276.6-0");
        Set(_other, otherRelease);

        new PostgreSqlDateTimeColumnFloor(() => _releases).IsReached().ShouldEqual(reached);
    }

    [Fact]
    public void should_allow_new_column_types_on_a_new_installation()
    {
        Set(_local, "19.276.6-0");
        _silos.Remove(_other);
        Publish();

        new PostgreSqlDateTimeColumnFloor(() => _releases).IsReached().ShouldBeTrue();
    }
}
