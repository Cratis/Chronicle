// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Validates support for removing a pinned namespace incarnation. A kernel without the capability ignores the expected
/// incarnation and removes whatever is current, so an absent or unknown capability refuses.
/// </summary>
internal static class NamespaceRemovalSupport
{
    /// <summary>
    /// Requires an explicitly advertised namespace removal incarnation capability.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <exception cref="NamespaceBindingsNotSupported">The capability is absent or unknown.</exception>
    internal static void Require(IChronicleConnection connection)
    {
        if (connection is not IKernelCapabilities { CapabilitiesAreKnown: true } capabilities ||
            !capabilities.Capabilities.Contains(KernelCapabilities.NamespaceRemovalIncarnations))
        {
            throw new NamespaceBindingsNotSupported();
        }
    }
}
