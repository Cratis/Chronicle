// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// The budget applied to event sequence histogram queries.
/// </summary>
public class Histograms
{
    /// <summary>
    /// Gets the maximum number of time buckets the query can cover.
    /// </summary>
    public int MaximumBuckets { get; init; } = 2_000;

    /// <summary>
    /// Gets the maximum aggregation duration in seconds.
    /// </summary>
    public int TimeoutSeconds { get; init; } = 10;

    /// <summary>
    /// Validate that both budgets are positive and representable by the storage providers.
    /// </summary>
    /// <returns>Validation errors, if any.</returns>
    internal IEnumerable<ValidationResult> Validate()
    {
        if (MaximumBuckets <= 0)
        {
            yield return new ValidationResult("Histograms.MaximumBuckets must be positive.", ["Histograms.MaximumBuckets"]);
        }

        // Keep the budget expressible by storage providers that use signed millisecond limits.
        if (TimeoutSeconds is <= 0 or > int.MaxValue / 1_000)
        {
            yield return new ValidationResult($"Histograms.TimeoutSeconds must be between 1 and {int.MaxValue / 1_000}.", ["Histograms.TimeoutSeconds"]);
        }
    }
}
