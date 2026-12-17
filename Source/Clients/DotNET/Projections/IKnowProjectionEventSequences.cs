// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Knows which event sequence the projection for a read model observes.
/// </summary>
internal interface IKnowProjectionEventSequences
{
    /// <summary>
    /// Gets the event sequence used by the projection that maintains a read model.
    /// </summary>
    /// <param name="readModelType">Type of read model to get the sequence for.</param>
    /// <returns>The projection's event sequence, or <see cref="EventSequenceId.Log"/> if none is registered.</returns>
    EventSequenceId GetEventSequenceIdForModel(Type readModelType);
}
