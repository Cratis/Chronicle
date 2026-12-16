// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_HeldBackDeliveryFloor;

public class when_a_silo_has_not_published_its_release : given.a_cluster
{
    bool _result;

    void Establish() => Cluster(1, 0, (ClusterReleaseBoundary.HeldBackDeliveries, 2));

    void Because() => _result = HeldBackDeliveryFloor.IsReached(_releases);

    [Fact] void should_not_be_reached() => _result.ShouldBeFalse();
}
