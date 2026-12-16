// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_ClusterMembership;

/// <summary>
/// Specifies confirming one cluster with the two expected kernels.
/// </summary>
public class when_both_kernels_are_active_in_the_run_cluster : Specification
{
    readonly IPEndPoint _first = IPEndPoint.Parse("172.20.0.2:11111");
    readonly IPEndPoint _second = IPEndPoint.Parse("172.20.0.3:11111");
    ClusterMembership[] _active;
    bool _satisfied;

    void Establish() => _active = [new("run", _second), new("run", _first)];

    void Because() => _satisfied = ClusterMembership.IsOneCluster("run", _first, _second, _active);

    [Fact] void should_satisfy_the_precondition() => _satisfied.ShouldBeTrue();
}
