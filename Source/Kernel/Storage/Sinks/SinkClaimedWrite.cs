// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Distinguishes multiple writes made by one event to the same row.
/// </summary>
public sealed record SinkClaimedWrite
{
    SinkClaimedWrite(string kind, string? futureId = null)
    {
        Kind = kind;
        FutureId = futureId;
    }

    /// <summary>
    /// Gets the main write.
    /// </summary>
    public static SinkClaimedWrite Main { get; } = new("m");

    /// <summary>
    /// Gets the write to a parent instance.
    /// </summary>
    public static SinkClaimedWrite Parent { get; } = new("p");

    /// <summary>
    /// Gets the code that identifies the kind of write in a stored claim.
    /// </summary>
    internal string Kind { get; }

    /// <summary>
    /// Gets the id of the future that caused the write, or null for other kinds.
    /// </summary>
    internal string? FutureId { get; }

    /// <summary>
    /// Identifies a write caused by a previously recorded future.
    /// </summary>
    /// <param name="id">The id of the future.</param>
    /// <returns>The write identity.</returns>
    public static SinkClaimedWrite ForFuture(string id) => new("f", id);
}
