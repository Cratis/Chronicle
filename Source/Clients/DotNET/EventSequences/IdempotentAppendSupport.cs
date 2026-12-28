// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Sequences;
using Cratis.Chronicle.Events;
using Grpc.Core;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Validates idempotent append support. Caller-supplied keys are never removed.
/// </summary>
internal static class IdempotentAppendSupport
{
    /// <summary>The first release with both guard-only validation and the settled-source re-check.</summary>
    static readonly Version _firstGuardedAppendVersion = new(19, 250, 1);

    /// <summary>
    /// Gets whether the connection advertises idempotent appends.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <returns>True when the capability is known and advertised.</returns>
    internal static bool IsSupported(IChronicleConnection connection) =>
        connection is IKernelCapabilities { CapabilitiesAreKnown: true } capabilities &&
        capabilities.Capabilities.Contains(KernelCapabilities.IdempotentAppends);

    /// <summary>
    /// Gets whether the connection has not established the kernel's capabilities and did not skip the check.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <returns>True when the capability check is enabled and its result is unknown.</returns>
    internal static bool IsUndetermined(IChronicleConnection connection) =>
        connection is IKernelCapabilities { CapabilitiesAreKnown: false } and not IKernelCompatibilityCheck { IsSkipped: true };

    /// <summary>
    /// Requires an explicitly advertised idempotent append capability.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <exception cref="IdempotentAppendsNotSupported">The capability is absent or unknown.</exception>
    internal static void Require(IChronicleConnection connection)
    {
        if (!IsSupported(connection))
        {
            throw new IdempotentAppendsNotSupported();
        }
    }

    /// <summary>
    /// Gets whether the kernel supports keyed batches, including releases known to support guarded keyed batches.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <returns>Whether keyed batch support has been established.</returns>
    internal static bool IsBatchSupported(IChronicleConnection connection) =>
        IsSupported(connection) || (connection is not IKernelCapabilities { CapabilitiesAreKnown: true } && HasGuardedAppendVersion(connection));

    /// <summary>
    /// Gets whether a batch needs guard-only validation that the kernel cannot guarantee for a keyed append.
    /// </summary>
    /// <param name="connection">The current kernel connection.</param>
    /// <param name="request">The batch's events and resolved concurrency scopes.</param>
    /// <returns>Whether a keyed append may ignore a requested guard.</returns>
    internal static bool RequiresUnkeyedGuards(IChronicleConnection connection, AppendManyForEventSourcesRequest request)
    {
        if (request.ConcurrencyScopes is not { } scopes || SupportsGuards(connection)) return false;

        var writtenSources = request.Events.Select(_ => _.EventSourceId).ToHashSet(StringComparer.Ordinal);
        var guardOnlyScopes = scopes.Where(_ => !writtenSources.Contains(_.EventSourceId));
        return guardOnlyScopes.Any(_ => _.Scope.ExpectsNoMatchingEvent || new EventSequenceNumber(_.Scope.SequenceNumber).IsActualValue);
    }

    /// <summary>
    /// Runs a keyed call, turning an Unimplemented reply from a kernel without the RPC into <see cref="IdempotentAppendsNotSupported"/>.
    /// </summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="call">The call to run.</param>
    /// <returns>The call's result.</returns>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel answered Unimplemented; nothing was appended.</exception>
    internal static async Task<TResult> Wrap<TResult>(Func<Task<TResult>> call)
    {
        try
        {
            return await call();
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new IdempotentAppendsNotSupported();
        }
    }

    static bool SupportsGuards(IChronicleConnection connection) =>
        (connection is IKernelCapabilities { CapabilitiesAreKnown: true } capabilities &&
            capabilities.Capabilities.Contains(KernelCapabilities.KeyedAppendGuards)) || HasGuardedAppendVersion(connection);

    static bool HasGuardedAppendVersion(IChronicleConnection connection) =>
        connection is IKernelServerVersion { ServerVersion: { } version } && version >= _firstGuardedAppendVersion;
}
