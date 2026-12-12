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
    /// <summary>
    /// Get the canonical text form of a key.
    /// </summary>
    /// <param name="key">The <see cref="Key"/>.</param>
    /// <returns>The composite key encoding for a composite key, otherwise the invariant text of the value.</returns>
    public static string Canonical(Key key) => key.Value switch
    {
        IDictionary<string, object?> parts => CompositeKeyEncoding.Encode(parts),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        null => string.Empty,
        var value => value.ToString() ?? string.Empty
    };
}
