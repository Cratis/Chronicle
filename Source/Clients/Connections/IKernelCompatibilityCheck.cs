// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Provides the compatibility check setting for the current kernel connection.
/// </summary>
internal interface IKernelCompatibilityCheck
{
    /// <summary>
    /// Gets whether the compatibility check is intentionally skipped.
    /// </summary>
    bool IsSkipped { get; }
}
