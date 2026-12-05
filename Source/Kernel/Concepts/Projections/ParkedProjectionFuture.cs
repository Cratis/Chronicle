// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents a <see cref="ProjectionFuture"/> that is parked and no longer part of the pending resolution work.
/// </summary>
/// <param name="Future">The parked future, with its full payload.</param>
/// <param name="Reason">Why it was parked.</param>
/// <param name="ParkedAt">When it was parked.</param>
public record ParkedProjectionFuture(ProjectionFuture Future, ParkReason Reason, DateTimeOffset ParkedAt);
