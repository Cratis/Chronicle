// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Baseline and counterfactual observations for one shape.</summary>
/// <param name="Shape">The shape label.</param>
/// <param name="Status">Whether the shape was measured and compared.</param>
/// <param name="Before">Baseline plan metrics.</param>
/// <param name="After">Metrics with the counterfactual applied.</param>
/// <param name="Note">Reason for missing or limited evidence.</param>
internal sealed record ShapeComparison(string Shape, string Status, PlanEvidence? Before = null, PlanEvidence? After = null, string? Note = null);
