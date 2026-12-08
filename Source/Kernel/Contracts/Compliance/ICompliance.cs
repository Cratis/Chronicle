// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Compliance;

/// <summary>
/// Defines the gRPC service contract for compliance operations.
/// </summary>
[Service]
public interface ICompliance
{
    /// <summary>
    /// Release (decrypt) PII-annotated properties in a JSON payload using the given subject as the key identifier.
    /// </summary>
    /// <param name="request">The <see cref="ReleaseRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="ReleaseResponse"/> with the decrypted payload or an error.</returns>
    [Operation]
    Task<ReleaseResponse> Release(ReleaseRequest request, CallContext context = default);

    /// <summary>
    /// Release (decrypt) PII-annotated properties in many JSON payloads that share one schema.
    /// </summary>
    /// <param name="request">The <see cref="ReleaseManyRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>A <see cref="ReleaseManyResponse"/> with one result per item in request order.</returns>
    [Operation]
    Task<ReleaseManyResponse> ReleaseMany(ReleaseManyRequest request, CallContext context = default);

    /// <summary>
    /// Delete (crypto-shred) the encryption key for the given identifier, making all PII encrypted under it unreadable.
    /// </summary>
    /// <param name="request">The <see cref="DeleteEncryptionKeyRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task DeleteEncryptionKey(DeleteEncryptionKeyRequest request, CallContext context = default);

    /// <summary>
    /// Authorize a new encryption key for a subject whose key was erased, so that a later lawful lifecycle can
    /// protect their data again under a fresh key.
    /// </summary>
    /// <param name="request">The <see cref="AllowNewEncryptionKeyRequest"/>.</param>
    /// <param name="context">gRPC call context.</param>
    /// <returns>Awaitable task.</returns>
    [Operation]
    Task AllowNewEncryptionKey(AllowNewEncryptionKeyRequest request, CallContext context = default);

    /// <summary>
    /// Erase a key and report event stores not covered by the caller's capabilities.
    /// </summary>
    /// <param name="request">The erasure request.</param>
    /// <param name="context">The current call.</param>
    /// <returns>The coverage response.</returns>
    [Operation]
    Task<DeleteEncryptionKeyResponse> DeleteEncryptionKeyWithCoverage(DeleteEncryptionKeyRequest request, CallContext context = default);

    /// <summary>
    /// Authorize a fresh key and report event stores not covered by the caller's capabilities.
    /// </summary>
    /// <param name="request">The new-key request.</param>
    /// <param name="context">The current call.</param>
    /// <returns>The coverage response.</returns>
    [Operation]
    Task<AllowNewEncryptionKeyResponse> AllowNewEncryptionKeyWithCoverage(AllowNewEncryptionKeyRequest request, CallContext context = default);
}
