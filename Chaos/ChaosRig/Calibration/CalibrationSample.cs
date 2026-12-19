// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// One kernel observation at a sample tick.
/// </summary>
/// <param name="Timestamp">The UTC timestamp shared by both kernels on this tick.</param>
/// <param name="Phase">The scenario phase at the start of the tick.</param>
/// <param name="Kernel">The kernel name in the topology.</param>
/// <param name="Ready">The result of the HTTP/2 readiness probe.</param>
/// <param name="Memory">The result of the Docker memory probe.</param>
internal sealed record CalibrationSample(DateTimeOffset Timestamp, string Phase, string Kernel, ReadyReading Ready, ContainerMemoryReading Memory);
