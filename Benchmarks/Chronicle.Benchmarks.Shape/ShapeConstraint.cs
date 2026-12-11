// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Describes a synthetic constraint, without registering it.
/// </summary>
/// <param name="Name">The synthetic constraint ID.</param>
/// <param name="Kind">The form of uniqueness to enforce.</param>
/// <param name="EventTypeIds">The event type IDs subject to the constraint.</param>
/// <param name="Property">The constrained property for a property constraint, otherwise null.</param>
public sealed record ShapeConstraint(string Name, ShapeConstraintKind Kind, ImmutableArray<string> EventTypeIds, string? Property);
