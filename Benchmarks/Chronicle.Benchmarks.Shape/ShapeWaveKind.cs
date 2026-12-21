// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Registration stages in the .NET client's order (Source/Clients/DotNET/EventStore.cs:965-997).
/// </summary>
public enum ShapeWaveKind
{
    /// <summary>
    /// Ensure the event store required by the harness.
    /// </summary>
    Store = 0,

    /// <summary>
    /// Ensure the namespace, once the event store exists.
    /// </summary>
    Namespace = 4,

    /// <summary>
    /// Register event types and event sources.
    /// </summary>
    Types = 1,

    /// <summary>
    /// Register read models.
    /// </summary>
    ReadModels = 2,

    /// <summary>
    /// Register constraints, projections, reactors, and reducers.
    /// </summary>
    Observers = 3
}
