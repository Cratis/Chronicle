// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// The exception that is thrown when the connected kernel does not support waiting for projections to catch up.
/// </summary>
/// <param name="innerException">The underlying RPC error.</param>
public class KernelDoesNotSupportCaughtUpWait(Exception innerException)
    : Exception("The connected Chronicle kernel does not support waiting for projections to catch up. Upgrade the kernel to use WaitTillCaughtUp.", innerException);
