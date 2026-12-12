// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Size readings from a provider's storage diagnostics.</summary>
/// <param name="DataBytes">Data bytes, inclusive of indexes when they cannot be measured separately.</param>
/// <param name="IndexBytes">Separate index bytes, or -1 when not available.</param>
/// <param name="Source">How the reading was obtained.</param>
internal sealed record ShapeStorageSize(long DataBytes, long IndexBytes, string Source);
