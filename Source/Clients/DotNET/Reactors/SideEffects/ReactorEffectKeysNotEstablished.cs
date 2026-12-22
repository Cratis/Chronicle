// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// The exception that is thrown when the kernel's capabilities are not established and the reactor's returned events cannot be keyed by their delivery.
/// Nothing was sent or appended.
/// </summary>
/// <remarks>
/// Retrying the delivery does not repeat the compatibility check; the connection repeats an unanswered one itself. A retry can succeed once the kernel's capabilities are established.
/// The partition can be quarantined if it exhausts its retries first.
/// </remarks>
public class ReactorEffectKeysNotEstablished : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReactorEffectKeysNotEstablished"/> class.
    /// </summary>
    public ReactorEffectKeysNotEstablished()
        : base("The Chronicle kernel's capabilities are not established on the current connection, so nothing was sent or appended. A retry can succeed once the kernel's capabilities are established. The partition can be quarantined if it exhausts its retries first.")
    {
    }
}
