// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>Tracks the operation and calling grain type of pending grain calls.</summary>
internal interface IPendingCallTracker
{
    /// <summary>Starts tracking a call without observer attribution.</summary>
    /// <param name="grainType">The grain interface name.</param>
    /// <param name="eventStore">The event store used for overload grouping.</param>
    /// <param name="method">The grain interface method name.</param>
    /// <param name="caller">The calling grain type, or the service label.</param>
    /// <returns>The handle used to end the call.</returns>
    PendingCall BeginPending(string grainType, string eventStore, string method, string caller);

    /// <summary>Starts tracking a subscriber call without changing its overload grouping.</summary>
    /// <param name="grainType">The grain interface name.</param>
    /// <param name="eventStore">The event store used for overload grouping.</param>
    /// <param name="subject">The observer to attribute the call to.</param>
    /// <param name="method">The grain interface method name.</param>
    /// <param name="caller">The calling grain type, or the service label.</param>
    /// <returns>The handle used to end the call.</returns>
    PendingCall BeginPending(string grainType, string eventStore, PendingCallSubject subject, string method, string caller);
}
