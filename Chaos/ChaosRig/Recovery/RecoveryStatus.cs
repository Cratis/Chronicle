// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Distinguishes successful recovery, proven failure and missing evidence.</summary>
internal enum RecoveryStatus
{
    /// <summary>The case lacked the required evidence.</summary>
    Incomplete = 0,

    /// <summary>The case proved a failure of an invariant.</summary>
    Violation = 1,

    /// <summary>All scenario conditions were verified.</summary>
    Recovered = 2
}
