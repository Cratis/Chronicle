// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>A marker whose append was acknowledged.</summary>
/// <param name="Namespace">The marker namespace.</param>
/// <param name="Value">The unique marker payload and event source key.</param>
internal sealed record ShapeMarker(string Namespace, string Value);
