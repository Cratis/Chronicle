// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// How a synthetic subscriber responds to an observation delivery.
/// </summary>
public enum ShapeSubscriberMode
{
    /// <summary>
    /// Answer the delivery immediately.
    /// </summary>
    Answer = 0,

    /// <summary>
    /// Answer the delivery after a delay.
    /// </summary>
    Delay = 1,

    /// <summary>
    /// Wait for cancellation without answering the delivery.
    /// </summary>
    Never = 2
}
