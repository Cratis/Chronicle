// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Defines what is known about a kernel's support for precise event type schemas.
/// </summary>
internal enum PreciseEventTypeSchemaSupport
{
    /// <summary>
    /// The compatibility check has not answered, or is skipped.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The kernel advertises support.
    /// </summary>
    Supported = 1,

    /// <summary>
    /// The kernel answered without advertising support.
    /// </summary>
    Unsupported = 2
}
