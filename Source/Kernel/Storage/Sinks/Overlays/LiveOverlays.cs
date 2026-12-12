// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Finds the overlay of a live rehearsal behind a sink.
/// </summary>
public static class LiveOverlays
{
    /// <summary>
    /// Get the overlay of a live rehearsal a sink writes through, if any.
    /// </summary>
    /// <param name="sink">The <see cref="ISink"/>.</param>
    /// <returns>The <see cref="OverlaySink"/> of the live rehearsal, or null when the sink does not belong to one or it is being replayed, which rebuilds it from the whole event log.</returns>
    public static OverlaySink? Of(ISink sink) => sink switch
    {
        OverlaySink { IsLive: true, IsReplaying: false } overlay => overlay,
        SnapshotSink snapshot => Of(snapshot.Inner),
        _ => null
    };
}
