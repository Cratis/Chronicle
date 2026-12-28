// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery;

public class when_getting_all_server_instances : given.a_cluster_with_two_silos
{
    ServerInstanceDetails[] _result = default!;

    async Task Because() => _result = [.. await _query.GetAll()];

    [Fact] void should_return_one_instance_per_silo() => _result.Length.ShouldEqual(2);

    [Fact] void should_return_the_address_status_cpu_and_memory_for_each_silo() => _result.ShouldContainOnly(
        new ServerInstanceDetails(_firstSilo.ToParsableString(), _firstSilo.ToParsableString(), "Active", 12.5, 1_000),
        new ServerInstanceDetails(_secondSilo.ToParsableString(), _secondSilo.ToParsableString(), "Active", 42, 2_000));
}
