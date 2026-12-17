// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// A key pair was generated for an enrollment or a renewal that has not been answered yet. It is kept so that a retry presents the same certificate
/// request, which is what lets the authority answer a retry instead of refusing it.
/// </summary>
/// <param name="Reason">What the key is for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
/// <param name="StagedAt">When the key was generated.</param>
/// <param name="StagingId">A random id of this staging, bound into the key wrapping. Unlike a timestamp it reads back exactly from every storage provider.</param>
/// <param name="ProtectedPrivateKey">The private key, wrapped by the key-encryption key exactly like the key of an installed identity, base64.</param>
/// <param name="IdentitySerial">The installed identity revision this key is for, or null before the first enrollment.</param>
[EventType]
public record FederationPendingKeyStaged(string Reason, DateTimeOffset StagedAt, string StagingId, string ProtectedPrivateKey, string? IdentitySerial = null)
{
    /// <inheritdoc/>
    public override string ToString() => nameof(FederationPendingKeyStaged);
}
