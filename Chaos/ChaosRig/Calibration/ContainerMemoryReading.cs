// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A single raw Docker stats reading (not adjusted for page cache).
/// </summary>
/// <param name="UsageBytes">The container usage, if available.</param>
/// <param name="LimitBytes">The effective container limit, if available.</param>
/// <param name="Error">Why no usable memory stats are available.</param>
internal sealed record ContainerMemoryReading(ulong? UsageBytes, ulong? LimitBytes, string? Error);
