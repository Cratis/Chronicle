// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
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

    /// <summary>
    /// Gets whether the document holds the target value at the path, descending through child collections and nested objects.
    /// </summary>
    /// <param name="document">The cached document.</param>
    /// <param name="pathSegments">The segments of the path.</param>
    /// <param name="segmentIndex">The segment to resolve next.</param>
    /// <param name="targetValue">The value to look for.</param>
    /// <returns>True if found, false if not.</returns>
    public static bool TryFindValueInDocument(ExpandoObject document, IPropertyPathSegment[] pathSegments, int segmentIndex, object targetValue)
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
            ? ValuesAreEqual(value, targetValue)
            : TryFindValueInChildren(value, pathSegments, segmentIndex, targetValue);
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
    /// <returns>The bucket keys.</returns>
    public static IEnumerable<string> BucketKeys(object value)
    {
        if (value is IDictionary<string, object?>)
        {
            yield return CompositeBucket;
            yield break;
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
    /// Times match to the millisecond, the precision a BSON date keeps.
    /// </summary>
    /// <param name="value">The cached value.</param>
    /// <param name="targetValue">The value to look for.</param>
    /// <returns>True if equal, false if not.</returns>
    public static bool ValuesAreEqual(object value, object targetValue)
    {
        if (value is IDictionary<string, object?>)
        {
            return targetValue is IDictionary<string, object?> && KeyValueEquality.AreEqual(value, targetValue);
        }

        return targetValue is not IDictionary<string, object?> &&
            (value.Equals(targetValue) ||
             (value.ToString() == targetValue.ToString() && !TimeValues.Differ(value, targetValue, KeptMilliseconds)));
    }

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

    static bool TryFindValueInChildren(object value, IPropertyPathSegment[] pathSegments, int segmentIndex, object targetValue) =>
        value switch
        {
            IEnumerable<object> collection => collection.OfType<ExpandoObject>().Any(item => TryFindValueInDocument(item, pathSegments, segmentIndex + 1, targetValue)),
            ExpandoObject nestedExpando => TryFindValueInDocument(nestedExpando, pathSegments, segmentIndex + 1, targetValue),
            _ => false
        };
}
