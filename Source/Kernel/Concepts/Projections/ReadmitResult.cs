// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents the outcome of re-admitting parked projection futures.
/// </summary>
/// <param name="Readmitted">The number of futures moved to pending.</param>
/// <param name="Skipped">
/// The number of futures that were checked and could not be moved to pending. When specific futures were requested, it is every requested one that was not
/// moved, including those that were not checked and those that are not parked.
/// </param>
/// <param name="Parked">The number of futures still parked.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Projections.ReadmitResult")]
public record ReadmitResult([property: Id(0)] int Readmitted, [property: Id(1)] int Skipped, [property: Id(2)] int Parked);
