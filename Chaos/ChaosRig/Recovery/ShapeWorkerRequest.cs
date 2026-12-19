// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A private parent-to-worker request to append a marker or check one already acknowledged.
/// </summary>
/// <param name="Id">The correlation identifier.</param>
/// <param name="Namespace">The target namespace.</param>
/// <param name="Marker">The marker to check, or null to append a new one.</param>
internal sealed record ShapeWorkerRequest(Guid Id, string Namespace, ShapeMarker? Marker);
