// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The uniqueness constraints represented in a workload.
/// </summary>
public enum ShapeConstraintKind
{
    /// <summary>
    /// Uniqueness of a scalar property value.
    /// </summary>
    UniqueProperty = 0,

    /// <summary>
    /// Uniqueness of an event type for an event source.
    /// </summary>
    UniqueEventType = 1
}
