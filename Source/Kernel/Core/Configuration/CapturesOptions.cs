// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Provides byte budgets for polling captures.
/// </summary>
/// <remarks>
/// A capture over either budget fails the poll without appending events or saving the new observation.
/// Each poll continues to fail until its source fits the budgets or the relevant limit is raised.
/// An oversized pending observation must fit the snapshot budget before it can be replayed.
/// </remarks>
public class CapturesOptions
{
    /// <summary>
    /// Gets the maximum number of bytes read from an HTTP capture response body. Must be positive.
    /// </summary>
    /// <remarks>Defaults to 16 MiB to allow for response formatting and items that are not retained in the snapshot.</remarks>
    public int MaximumResponseBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>
    /// Gets the maximum combined UTF-8 byte count of the keys and serialized items in a polling snapshot. Must be positive.
    /// </summary>
    /// <remarks>
    /// Defaults to 8 MiB: half the strictest supported document size limit (16 MiB), leaving space for storage
    /// encoding, per-item fields, and write-ahead metadata while still admitting the captures that fit before the
    /// budget existed. When raising the budget, allow for that overhead.
    /// </remarks>
    public int MaximumSnapshotBytes { get; init; } = 8 * 1024 * 1024;

    /// <summary>
    /// Gets the maximum number of pages a polling HTTP capture follows in one poll. Must be positive.
    /// </summary>
    /// <remarks>
    /// Defaults to 100. A capture can ask for fewer with <c language="text">pages</c>, never more. Reaching the limit with more pages
    /// still to follow fails the poll rather than returning a snapshot that is silently cut off.
    /// </remarks>
    public int MaximumPages { get; init; } = 100;
}
