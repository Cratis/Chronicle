// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// The exception that is thrown when another event is stored at the sequence number a projection future refers to.
/// </summary>
/// <param name="sequenceNumber">The sequence number the future refers to.</param>
public class ProjectionFutureEventMismatch(EventSequenceNumber sequenceNumber)
    : Exception($"The event stored at sequence number '{sequenceNumber}' is not the one the projection future refers to.");
