// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents whether an event store subscription listens to its event types.
/// </summary>
public enum EventStoreSubscriptionReadiness
{
    /// <summary>
    /// The subscription listens to its event types; events appended to the source from now on reach it.
    /// </summary>
    Ready = 0,

    /// <summary>
    /// The subscription did not listen to its event types within the wait.
    /// </summary>
    NotReady = 1,

    /// <summary>
    /// The kernel cannot report readiness because it predates the readiness check.
    /// </summary>
    Unknown = 2
}
