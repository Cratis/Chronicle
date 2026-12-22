// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintDefinitionExtensions.when_getting_properties_and_values;

public class and_date_time_values_are_different_instants : given.a_timestamp_constraint
{
    string _hash;

    void Because() => _hash = PropertiesAndValues("2025-01-02T03:04:05+01:00").GetValue();

    [Fact] void should_not_use_the_key_for_the_utc_value_with_the_same_clock_time() => _hash.ShouldNotEqual(LegacyUtcHash);
}
