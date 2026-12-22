// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Represents the outcome of matching a root join event against existing read models.
/// </summary>
public enum JoinMatch
{
    /// <summary>
    /// The event was not resolved as a root join, or the outcome is not relevant.
    /// </summary>
    NotAJoin = 0,

    /// <summary>
    /// The join matched an existing read model.
    /// </summary>
    Matched = 1,

    /// <summary>
    /// The join matched no read model.
    /// </summary>
    Unmatched = 2,

    /// <summary>
    /// The join matched no read model and the projection opted in to apply the every-event mappings instead.
    /// </summary>
    UnmatchedWithFallback = 3
}
