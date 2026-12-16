// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Lifecycle snapshots at the same phase boundary for both kernels.
/// </summary>
/// <param name="Boundary">The fault boundary name.</param>
/// <param name="Timestamp">The UTC time the inspections were started.</param>
/// <param name="First">The kernel-a evidence.</param>
/// <param name="Second">The kernel-b evidence.</param>
internal sealed record CalibrationLifecycle(string Boundary, DateTimeOffset Timestamp, KernelContainerEvidence First, KernelContainerEvidence Second);
