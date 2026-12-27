// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Matches a value reached through a property path against the cached state of a bulk window.
/// </summary>
static class BulkStateValueMatch
{
    const string CompositeBucket = "composite";
    const string NullBucket = "\0null";
    const int MaximumCompositeDepth = 64;

    /// <summary>
    /// Gets whether the document holds the target value at the path, descending through child collections and nested objects.
    /// </summary>
    /// <param name="document">The cached document.</param>
    /// <param name="pathSegments">The segments of the path.</param>
    /// <param name="segmentIndex">The segment to resolve next.</param>
    /// <param name="targetValue">The value to look for.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>True if found, false if not.</returns>
    public static bool TryFindValueInDocument(ExpandoObject document, IPropertyPathSegment[] pathSegments, int segmentIndex, object targetValue, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date)
    {
        if (segmentIndex >= pathSegments.Length)
        {
            return false;
        }

        var currentSegment = pathSegments[segmentIndex];
        var dict = (IDictionary<string, object?>)document;

        if (!dict.TryGetValue(currentSegment.Value, out var value) || value is null)
        {
            return false;
        }

        return segmentIndex == pathSegments.Length - 1
            ? ValuesAreEqual(value, targetValue, timeOfDayFormat)
            : TryFindValueInChildren(value, pathSegments, segmentIndex, targetValue, timeOfDayFormat);
    }

    /// <summary>
    /// Gets every value the path reaches in the document, using the same traversal as <see cref="TryFindValueInDocument"/>.
    /// </summary>
    /// <param name="document">The cached document.</param>
    /// <param name="pathSegments">The segments of the path.</param>
    /// <returns>The non-null values found at the end of the path.</returns>
    public static IEnumerable<object> ExtractLeafValues(ExpandoObject document, IPropertyPathSegment[] pathSegments) =>
        ExtractLeafValues(document, pathSegments, 0);

    /// <summary>
    /// Gets the bucket keys a value is indexed and probed under. Two values for which <see cref="ValuesAreEqual"/> holds always share a bucket key.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>The bucket keys.</returns>
    public static IEnumerable<string> BucketKeys(object value, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date)
    {
        if (value is IDictionary<string, object?>)
        {
            yield return CompositeBucket;
            yield break;
        }

        if (timeOfDayFormat == TimeOfDayFormat.Text)
        {
            value = NormalizeTimeOfDay(value);
        }

        yield return $"s:{value.ToString() ?? NullBucket}";

        // These types are equal under Equals while their ToString differ, so they need a normalized key of their own.
        switch (value)
        {
            case DateTimeOffset dateTimeOffset:
                yield return $"t:{dateTimeOffset.UtcTicks}";
                break;
            case decimal number:
                yield return $"d:{number.GetHashCode()}";
                break;
            case double number:
                yield return number == 0 ? "f:0" : $"f:{number.ToString("R", CultureInfo.InvariantCulture)}";
                break;
            case float number:
                yield return number == 0 ? "f:0" : $"f:{number.ToString("R", CultureInfo.InvariantCulture)}";
                break;
        }
    }

    /// <summary>
    /// Compares composite dictionaries structurally and other values by equality or text.
    /// A composite dictionary never matches a non-dictionary value, including JSON text.
    /// Times match to the precision the store keeps: the millisecond of a BSON date, or every digit of a time of day stored as text.
    /// </summary>
    /// <param name="value">The cached value.</param>
    /// <param name="targetValue">The value to look for.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>True if equal, false if not.</returns>
    public static bool ValuesAreEqual(object value, object targetValue, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date)
    {
        if (value is IDictionary<string, object?>)
        {
            return targetValue is IDictionary<string, object?> && (timeOfDayFormat == TimeOfDayFormat.Text
                ? TextCompositeValuesAreEqual(value, targetValue)
                : KeyValueEquality.AreEqual(value, targetValue));
        }

        if (timeOfDayFormat == TimeOfDayFormat.Text)
        {
            value = NormalizeTimeOfDay(value);
            targetValue = NormalizeTimeOfDay(targetValue);
        }

        return targetValue is not IDictionary<string, object?> &&
            (value.Equals(targetValue) ||
             (value.ToString() == targetValue.ToString() && !TimeValues.Differ(value, targetValue, KeptMilliseconds)));
    }

    /// <summary>
    /// Gets whether two values are the same time of day in a store keeping it as text, also when only one of them is that text.
    /// Composite values are compared part by part. Other values are never converted to text to make them match.
    /// </summary>
    /// <param name="value">The cached value.</param>
    /// <param name="targetValue">The value to look for.</param>
    /// <returns>True if the store keeps the same text for both, false if not.</returns>
    internal static bool TimesKeptAsTextAreEqual(object value, object targetValue) =>
        value is IDictionary<string, object?>
            ? targetValue is IDictionary<string, object?> && TextCompositeValuesAreEqual(value, targetValue)
            : NormalizeTimeOfDay(value) is string text && NormalizeTimeOfDay(targetValue) is string targetText && text == targetText;

    /// <summary>
    /// Gets the number the store keeps for a time: the ticks of a time of day stored as text, otherwise <see cref="KeptMilliseconds"/>.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>The kept number.</returns>
    internal static long Kept(object time, TimeOfDayFormat timeOfDayFormat) =>
        timeOfDayFormat == TimeOfDayFormat.Text ? KeptWithTimeOfDayAsText(time) : KeptMilliseconds(time);

    /// <summary>
    /// Gets the milliseconds a BSON date keeps for a time, cut the way <see cref="BsonValueExtensions"/> writes it.
    /// Before 1970 an instant is cut to the earlier millisecond and a <see cref="DateTime"/> to the later one.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <returns>The number of milliseconds.</returns>
    internal static long KeptMilliseconds(object time) => time switch
    {
        DateTimeOffset instant => instant.ToUnixTimeMilliseconds(),
        DateTime dateTime => (dateTime.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond,
        _ => TimeValues.Ticks(time) / TimeSpan.TicksPerMillisecond
    };

    static IEnumerable<object> ExtractLeafValues(ExpandoObject document, IPropertyPathSegment[] pathSegments, int segmentIndex)
    {
        if (segmentIndex >= pathSegments.Length)
        {
            yield break;
        }

        var dict = (IDictionary<string, object?>)document;
        if (!dict.TryGetValue(pathSegments[segmentIndex].Value, out var value) || value is null)
        {
            yield break;
        }

        if (segmentIndex == pathSegments.Length - 1)
        {
            yield return value;
            yield break;
        }

        switch (value)
        {
            case IEnumerable<object> collection:
                foreach (var leaf in collection.OfType<ExpandoObject>().SelectMany(item => ExtractLeafValues(item, pathSegments, segmentIndex + 1)))
                {
                    yield return leaf;
                }

                break;
            case ExpandoObject nested:
                foreach (var leaf in ExtractLeafValues(nested, pathSegments, segmentIndex + 1))
                {
                    yield return leaf;
                }

                break;
        }
    }

    static object NormalizeTimeOfDay(object value) => TimeValues.Unwrap(value) is TimeOnly time
        ? BsonValueExtensions.FormatTimeOfDay(time)
        : value;

    static bool TextCompositeValuesAreEqual(object value, object targetValue) =>
        TryNormalizeCompositeValue(value, 0, out var normalized) &&
        TryNormalizeCompositeValue(targetValue, 0, out var normalizedTarget) &&
        KeyValueEquality.AreEqual(normalized, normalizedTarget);

    static bool TryNormalizeCompositeValue(object? value, int depth, out object? normalized)
    {
        normalized = value;

        // Reject overly deep or cyclic keys, as structural key equality does.
        if (depth > MaximumCompositeDepth) return false;

        switch (value)
        {
            case IDictionary<string, object?> members:
                var result = new Dictionary<string, object?>(members.Count, StringComparer.Ordinal);
                foreach (var (name, member) in members)
                {
                    if (!TryNormalizeCompositeValue(member, depth + 1, out var normalizedMember)) return false;
                    result.Add(name, normalizedMember);
                }
                normalized = result;
                break;

            case IList items:
                var normalizedItems = new object?[items.Count];
                for (var index = 0; index < items.Count; index++)
                {
                    if (!TryNormalizeCompositeValue(items[index], depth + 1, out normalizedItems[index])) return false;
                }
                normalized = normalizedItems;
                break;

            case not null:
                normalized = NormalizeTimeOfDay(value);
                break;
        }

        return true;
    }

    static long KeptWithTimeOfDayAsText(object time) => time is TimeOnly timeOfDay ? timeOfDay.Ticks : KeptMilliseconds(time);

    static bool TryFindValueInChildren(object value, IPropertyPathSegment[] pathSegments, int segmentIndex, object targetValue, TimeOfDayFormat timeOfDayFormat) =>
        value switch
        {
            IEnumerable<object> collection => collection.OfType<ExpandoObject>().Any(item => TryFindValueInDocument(item, pathSegments, segmentIndex + 1, targetValue, timeOfDayFormat)),
            ExpandoObject nestedExpando => TryFindValueInDocument(nestedExpando, pathSegments, segmentIndex + 1, targetValue, timeOfDayFormat),
            _ => false
        };
}
