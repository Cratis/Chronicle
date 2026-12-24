// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Tells times and dates apart that have the same default text, which leaves out seconds for a <see cref="TimeOnly"/> and fractions of a second for a <see cref="DateTime"/> and a <see cref="DateTimeOffset"/>.
/// </summary>
internal static class TimeValues
{
    /// <summary>
    /// Gets whether two values are of the same time type and differ at the precision the store keeps.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="target">The value to compare with.</param>
    /// <param name="ticksKept">The smallest step the store keeps, in ticks. A stored value has lost anything finer, while the value to compare with may still hold it.</param>
    /// <returns>True if both are times that differ, false if they are the same time or are not both of the same time type.</returns>
    internal static bool Differ(object value, object target, long ticksKept) =>
        (Unwrap(value), Unwrap(target)) switch
        {
            (TimeOnly left, TimeOnly right) => left.Ticks / ticksKept != right.Ticks / ticksKept,
            (DateTime left, DateTime right) => SinceEpoch(left.Ticks, ticksKept) != SinceEpoch(right.Ticks, ticksKept),
            (DateTimeOffset left, DateTimeOffset right) => SinceEpoch(left.UtcTicks, ticksKept) != SinceEpoch(right.UtcTicks, ticksKept),
            _ => false
        };

    /// <summary>
    /// Counts from the Unix epoch, because BSON dates are cut towards it: earlier dates lose their finer digits upwards.
    /// </summary>
    /// <param name="ticks">The ticks of the date.</param>
    /// <param name="ticksKept">The smallest step the store keeps, in ticks.</param>
    /// <returns>The number of whole steps from the Unix epoch.</returns>
    static long SinceEpoch(long ticks, long ticksKept) => (ticks - DateTime.UnixEpoch.Ticks) / ticksKept;

    static object? Unwrap(object value) => value.IsConcept() ? value.GetConceptValue() : value;
}
