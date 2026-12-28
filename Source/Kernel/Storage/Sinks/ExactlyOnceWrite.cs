// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The write shapes for which a sink states its exactly-once guarantee.
/// </summary>
public enum ExactlyOnceWrite
{
    /// <summary>
    /// One document written by several event sources.
    /// </summary>
    Document = 0,

    /// <summary>
    /// The root and its joins for one event, committed together as a cycle keyed by the incoming partition.
    /// </summary>
    RootJoins = 1
}
