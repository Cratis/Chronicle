// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents whether the read model of a rehearsal or branch is being replayed, shared by every overlay of it in a silo.
/// </summary>
/// <remarks>
/// A replay is begun through one overlay and written through others: the sinks of a rehearsal or branch hand out a new
/// overlay each time one is asked for, over the same cached sinks. Those sinks keep their replay mode themselves; this
/// keeps the overlay's.
/// </remarks>
public class OverlayReplay
{
    volatile bool _isActive;

    /// <summary>
    /// Gets whether the read model is being replayed.
    /// </summary>
    public bool IsActive => _isActive;

    /// <summary>
    /// Mark the read model as being replayed.
    /// </summary>
    public void Begin() => _isActive = true;

    /// <summary>
    /// Mark the replay of the read model as ended.
    /// </summary>
    public void End() => _isActive = false;
}
