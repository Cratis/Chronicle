// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The key and the lease that authorizes an operation to use it.
/// </summary>
/// <param name="Key">The local private key, owned by this lease.</param>
/// <param name="StagingId">The identifier of the staged key.</param>
/// <param name="OperationId">The identifier of the operation holding the lease.</param>
/// <param name="LeaseUntil">The deadline for using the key.</param>
public sealed record FederationPendingKeyLease(ECDsa Key, string StagingId, string OperationId, DateTimeOffset LeaseUntil) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose() => Key.Dispose();
}
