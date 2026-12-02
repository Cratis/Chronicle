// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Configuration for pruning crash dumps at startup.
/// </summary>
public class CrashDumps
{
    /// <summary>
    /// Gets the number of newest matching crash dumps to keep. Zero disables pruning.
    /// </summary>
    public int Retain { get; init; }
}
