// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>One proposed value and the metric or configuration that informed it.</summary>
/// <param name="Value">The proposed value, or null when the evidence was unavailable.</param>
/// <param name="SourceMetric">The recipe and names of the underlying evidence.</param>
internal sealed record ProposedCalibrationValue(double? Value, string SourceMetric);
