// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// The exception that is thrown when the event a stored projection future refers to is not in the event sequence.
/// </summary>
/// <param name="sequenceNumber">The sequence number the future refers to.</param>
public class MissingEventForProjectionFuture(EventSequenceNumber sequenceNumber)
    : Exception($"The event at sequence number '{sequenceNumber}' for a projection future is not in the event sequence.");
