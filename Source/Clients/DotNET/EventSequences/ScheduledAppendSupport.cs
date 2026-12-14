// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Grpc.Core;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Establishes whether the kernel the client is connected to can schedule appends.
/// </summary>
static class ScheduledAppendSupport
{
    /// <summary>
    /// Gets whether the kernel advertises scheduled appends.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <returns>True when it does, false when it does not or its capabilities are not known.</returns>
    internal static bool IsSupported(IChronicleConnection connection) =>
        connection is IKernelCapabilities { CapabilitiesAreKnown: true } capabilities &&
        capabilities.Capabilities.Contains(KernelCapabilities.ScheduledAppends);

    /// <summary>
    /// Gets whether the kernel commits scheduled appends together with the events of an append.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <returns>True when it does, false when it does not or its capabilities are not known.</returns>
    internal static bool IsSupportedWithAppend(IChronicleConnection connection) =>
        connection is IKernelCapabilities { CapabilitiesAreKnown: true } capabilities &&
        capabilities.Capabilities.Contains(KernelCapabilities.AppendWithSchedules);

    /// <summary>
    /// Requires that the kernel commits scheduled appends together with the events of an append.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <exception cref="ScheduledAppendsNotSupported">The capability is absent or unknown.</exception>
    internal static void RequireWithAppend(IChronicleConnection connection)
    {
        if (!IsSupportedWithAppend(connection))
        {
            throw new ScheduledAppendsNotSupported();
        }
    }

    /// <summary>
    /// Requires that the kernel supports scheduled appends.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <exception cref="ScheduledAppendsNotSupported">The capability is absent or unknown.</exception>
    internal static void Require(IChronicleConnection connection)
    {
        if (!IsSupported(connection))
        {
            throw new ScheduledAppendsNotSupported();
        }
    }

    /// <summary>
    /// Runs a call, reporting a silo that does not know the operation as not supporting scheduled appends.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="call">The call.</param>
    /// <returns>The result of the call.</returns>
    /// <exception cref="ScheduledAppendsNotSupported">The silo answered the operation as unimplemented.</exception>
    internal static async Task<TResult> Wrap<TResult>(Func<Task<TResult>> call)
    {
        try
        {
            return await call();
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new ScheduledAppendsNotSupported();
        }
    }
}
