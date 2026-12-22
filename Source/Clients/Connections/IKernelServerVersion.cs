// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Provides the release version reported by the current kernel in the compatibility handshake.
/// </summary>
internal interface IKernelServerVersion
{
    /// <summary>
    /// Gets the numeric release version, or <see langword="null"/> when not known.
    /// </summary>
    Version? ServerVersion { get; }
}
