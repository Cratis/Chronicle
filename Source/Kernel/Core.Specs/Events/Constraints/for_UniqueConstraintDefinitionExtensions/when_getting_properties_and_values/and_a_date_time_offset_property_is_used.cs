// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintDefinitionExtensions.when_getting_properties_and_values;

public class and_a_date_time_offset_property_is_used : given.a_timestamp_constraint
{
    [Theory]
    [InlineData(UtcValue)]
    [InlineData("2025-01-02T04:04:05+01:00")]
    [InlineData("2025-01-02T08:34:05+05:30")]
    public void should_use_the_utc_key(string timestamp) => PropertiesAndValues(timestamp, "date-time-offset").GetValue().ShouldEqual(LegacyUtcHash);
}
