// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Represents a partition that is held because the encryption key store cannot answer for its state.
/// </summary>
/// <remarks>
/// Reducing without the stored values, or saving a state that could not be protected, would lose what is stored. The
/// partition fails with nothing handled instead, so it is delivered again from its stored state.
/// </remarks>
internal static class HeldPartition
{
    /// <summary>
    /// Gets the result of a held partition. Its message names neither the subject nor any content.
    /// </summary>
    internal static ObserverSubscriberResult Result { get; } =
        ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The protected state could not be read or saved because the encryption key store could not answer. Delivery resumes when the key can be read again.") with
        {
            Kind = FailureKind.ProtectedContentUnavailable
        };
}
