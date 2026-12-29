// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Tells times and dates apart that have the same default text, which leaves out seconds for a <see cref="TimeOnly"/> and fractions of a second for a <see cref="DateTime"/> and a <see cref="DateTimeOffset"/>.
/// </summary>
internal static class TimeValues
{
    /// <summary>
    /// Gets whether two values are of the same time type and are kept as different values by the store.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <param name="target">The value to compare with, which may hold finer digits than the store keeps.</param>
    /// <param name="kept">Gets the number the store keeps for a <see cref="TimeOnly"/>, a <see cref="DateTime"/> or a <see cref="DateTimeOffset"/>. It must cut finer digits in the same direction as the store does.</param>
    /// <returns>True if both are times that differ, false if they are the same time or are not both of the same time type.</returns>
    internal static bool Differ(object value, object target, Func<object, long> kept) =>
        (Unwrap(value), Unwrap(target)) switch
        {
            (TimeOnly left, TimeOnly right) => kept(left) != kept(right),
            (DateTime left, DateTime right) => kept(left) != kept(right),
            (DateTimeOffset left, DateTimeOffset right) => kept(left) != kept(right),
            _ => false
        };

    /// <summary>
    /// Gets every digit of a time, for a store that keeps all of them.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <returns>The number of ticks, in UTC for a <see cref="DateTimeOffset"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a time.</exception>
    internal static long Ticks(object time) => time switch
    {
        TimeOnly timeOnly => timeOnly.Ticks,
        DateTime dateTime => dateTime.Ticks,
        DateTimeOffset instant => instant.UtcTicks,
        _ => throw new ArgumentOutOfRangeException(nameof(time), time.GetType(), "The value is not a time")
    };

    /// <summary>
    /// Gets the value a concept holds, or the value itself when it is not a concept.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value held.</returns>
    internal static object? Unwrap(object value) => value.IsConcept() ? value.GetConceptValue() : value;
}
