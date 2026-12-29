// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents how much of an owed rebuild has a stored job.
/// </summary>
/// <param name="Covered">The indexes a stored job rebuilds, including those covered before.</param>
/// <param name="Shortfalls">What is still owed.</param>
public record ConstraintReindexCoverage(
    IReadOnlyCollection<ConstraintIndexTarget> Covered,
    IReadOnlyCollection<ConstraintReindexShortfall> Shortfalls)
{
    /// <summary>
    /// Gets a value indicating whether nothing is owed anymore.
    /// </summary>
    public bool IsComplete => Shortfalls.Count == 0;
}
