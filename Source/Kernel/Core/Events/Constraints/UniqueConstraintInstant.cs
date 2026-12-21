// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Normalizes the date-time values used in unique constraint keys to UTC instants.
/// </summary>
internal static class UniqueConstraintInstant
{
    /// <summary>
    /// Gets the UTC instant if the value is a date-time.
    /// </summary>
    /// <param name="value">The property value.</param>
    /// <param name="utc">The date-time in UTC, if present.</param>
    /// <returns>Whether the value was a date-time.</returns>
    internal static bool TryGetUtc(object? value, out DateTime utc)
    {
        switch (value)
        {
            case DateTime dateTime:
                utc = ToUtc(dateTime);
                return true;
            case DateTimeOffset dateTimeOffset:
                utc = ToUtc(dateTimeOffset);
                return true;
            default:
                utc = default;
                return false;
        }
    }

    /// <summary>
    /// Gets the instant in UTC, treating a date-time without a specified kind as UTC.
    /// </summary>
    /// <param name="value">The date-time.</param>
    /// <returns>The instant in UTC.</returns>
    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => value
    };

    /// <summary>
    /// Gets the UTC instant represented by an offset-bearing date-time.
    /// </summary>
    /// <param name="value">The date-time and its offset.</param>
    /// <returns>The instant in UTC.</returns>
    internal static DateTime ToUtc(DateTimeOffset value) => value.UtcDateTime;
}
