// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Defines what started the re-admission of parked projection futures.
/// </summary>
public enum ReadmitSource
{
    /// <summary>
    /// An operator asked for it.
    /// </summary>
    Operator = 0,

    /// <summary>
    /// The kernel started it.
    /// </summary>
    Automatic = 1
}
