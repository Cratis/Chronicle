// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating_neo4j_connection_pool;

public class and_max_connection_pool_size_is_unlimited : given_a_neo4j_setting
{
    protected override string Key => "MaxConnectionPoolSize";
    protected override string Value => "-1";

    [Fact] void should_start() => _error.ShouldBeNull();
}
