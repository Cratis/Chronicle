// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>Records the time the kernel waits for a subscriber call.</summary>
internal interface ISubscriberCallTelemetry
{
    /// <summary>Records one completed wait.</summary>
    /// <param name="eventStore">The event store owning the observer.</param>
    /// <param name="observerType">The observer's registered type.</param>
    /// <param name="outcome">The bounded call outcome.</param>
    /// <param name="duration">The time from dispatch until the outcome was known.</param>
    void Record(EventStoreName eventStore, ObserverType observerType, string outcome, TimeSpan duration);
}
