// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating_neo4j_connection_pool;

public class and_connection_acquisition_timeout_is_zero : given_a_neo4j_setting
{
    protected override string Key => "ConnectionAcquisitionTimeout";
    protected override string Value => "00:00:00";

    [Fact] void should_refuse_startup() => _error.ShouldBeOfExactType<OptionsValidationException>();
    [Fact] void should_name_the_invalid_setting() => _error!.Message.ShouldContain("Neo4j.ConnectionAcquisitionTimeout must be greater than zero.");
}
