// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents what the event sequence of a projection holds at the sequence number of a waiting child stored as a copy.
/// </summary>
internal enum ProjectionFutureCopyOrigin
{
    /// <summary>The event the copy was made from.</summary>
    SameEvent = 0,

    /// <summary>Another event, so the copy was made from another event sequence.</summary>
    AnotherEvent = 1,

    /// <summary>The event the copy was made from, which has been redacted.</summary>
    RedactedEvent = 2
}
