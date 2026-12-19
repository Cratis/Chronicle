// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A private worker-to-parent message carrying a session update or the result of a marker request.
/// </summary>
/// <param name="State">The new session state, if this is an update.</param>
/// <param name="RequestId">The correlation identifier for a response.</param>
/// <param name="Marker">The marker appended or found, if any.</param>
internal sealed record ShapeWorkerMessage(ShapeClientState? State, Guid RequestId = default, ShapeMarker? Marker = null);
