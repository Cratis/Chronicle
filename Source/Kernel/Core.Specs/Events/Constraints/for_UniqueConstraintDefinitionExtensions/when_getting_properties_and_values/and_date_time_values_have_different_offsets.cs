// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintDefinitionExtensions.when_getting_properties_and_values;

public class and_date_time_values_have_different_offsets : given.a_timestamp_constraint
{
    [Theory]
    [InlineData(UtcValue)]
    [InlineData("2025-01-02T04:04:05+01:00")]
    [InlineData("2025-01-02T08:34:05+05:30")]
    public void should_keep_the_legacy_utc_key(string timestamp)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.DateSeparator = ".";
        IReadOnlyList<UniqueConstraintPropertyAndValue> properties;
        try
        {
            CultureInfo.CurrentCulture = culture;
            properties = PropertiesAndValues(timestamp);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        (properties.Single().Value, properties.GetValue()).ShouldEqual(("01/02/2025 03:04:05", LegacyUtcHash));
    }
}
