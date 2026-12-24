// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Gives read model keys the canonical text form tombstones are stored by.
/// </summary>
public static class OverlayKeys
{
    const string TimeOfDayPrefix = "~t1:";
    const string InstantPrefix = "~i1:";

    /// <summary>
    /// Get the canonical text form of a key.
    /// </summary>
    /// <param name="key">The <see cref="Key"/>.</param>
    /// <param name="keptTime">Gets the number the store keeps for a time, see <see cref="ISink.KeptTime"/>.</param>
    /// <returns>A marker and the number the store keeps for a time, otherwise the <see cref="DefaultText"/>.</returns>
    /// <remarks>
    /// The default text of a time leaves out digits the store keeps, so two instances could share it. The markers make
    /// sure the text of a time is never the default text of another key.
    /// </remarks>
    public static string Canonical(Key key, Func<object, long> keptTime) =>
        (key.Value is null ? null : TimeValues.Unwrap(key.Value)) switch
        {
            TimeOnly time => Marked(TimeOfDayPrefix, keptTime(time)),
            DateTime time => Marked(InstantPrefix, keptTime(time)),
            DateTimeOffset time => Marked(InstantPrefix, keptTime(time)),
            _ => DefaultText(key)
        };

    /// <summary>
    /// Get the default text form of a key, which tombstones of every key were stored by before times got their own form.
    /// </summary>
    /// <param name="key">The <see cref="Key"/>.</param>
    /// <returns>The composite key encoding for a composite key, otherwise the invariant text of the value.</returns>
    public static string DefaultText(Key key) => key.Value switch
    {
        IDictionary<string, object?> parts => CompositeKeyEncoding.Encode(parts),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        null => string.Empty,
        var value => value.ToString() ?? string.Empty
    };

    static string Marked(string prefix, long number) => $"{prefix}{number.ToString(CultureInfo.InvariantCulture)}";
}
