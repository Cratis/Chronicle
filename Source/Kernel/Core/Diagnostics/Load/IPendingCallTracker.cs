// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>Tracks pending subscriber calls whose observer is known to the caller.</summary>
internal interface IPendingCallTracker
{
    /// <summary>Starts tracking a call without changing its overload grouping.</summary>
    /// <param name="grainType">The grain interface name.</param>
    /// <param name="eventStore">The event store used for overload grouping.</param>
    /// <param name="subject">The observer to attribute the call to.</param>
    /// <returns>The handle used to end the call.</returns>
    PendingCall BeginPending(string grainType, string eventStore, PendingCallSubject subject);
}
