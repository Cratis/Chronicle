// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// The target snapshot of a polling capture exceeds its byte budget.
/// </summary>
/// <param name="limit">The configured byte budget.</param>
public class CaptureSnapshotTooLarge(int limit)
    : Exception($"The capture snapshot exceeds Captures.MaximumSnapshotBytes ({limit} bytes).");
