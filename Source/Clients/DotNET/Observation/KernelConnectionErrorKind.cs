// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Defines how an error raised while talking to the kernel should be treated by an observer on the client.
/// </summary>
internal enum KernelConnectionErrorKind
{
    /// <summary>
    /// A genuine failure that is not explained by the connection to the kernel going away.
    /// </summary>
    Failure = 0,

    /// <summary>
    /// The call was cancelled or disposed, typically because the client or host is shutting down.
    /// </summary>
    Cancelled = 1,

    /// <summary>
    /// The kernel is stopping or unreachable - a transient loss of connection the client recovers from.
    /// </summary>
    ConnectionLost = 2,

    /// <summary>
    /// The kernel no longer knows this client's connection, for instance after the kernel node that held it restarted.
    /// Retrying the same stream with the same connection id can never succeed - the client has to reconnect.
    /// </summary>
    SessionLost = 3,

    /// <summary>
    /// The kernel refused access to the observer's connection id.
    /// </summary>
    ConnectionRefused = 4,

    /// <summary>
    /// The kernel enforced store entitlements and the observer no longer holds the required access.
    /// </summary>
    StoreAccessRefused = 5
}
