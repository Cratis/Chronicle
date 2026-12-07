// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Builds the bounded SQL lookup value for the otherwise unbounded awaited parent path and key.
/// </summary>
internal static class ProjectionFutureParentKeyHash
{
    /// <summary>
    /// Hashes a length-prefixed UTF-8 encoding of the parent path and canonical key.
    /// </summary>
    /// <param name="parentPath">The persisted parent path.</param>
    /// <param name="canonicalParentKey">The canonical parent key, when known.</param>
    /// <returns>The hexadecimal SHA-256 lookup value, or null for a fallback key.</returns>
    /// <remarks>Hash hits are only candidates: callers must compare the full path and key.</remarks>
    internal static string? Compute(string parentPath, string? canonicalParentKey)
    {
        if (canonicalParentKey is null) return null;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(hash, parentPath);
        Append(hash, canonicalParentKey);
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    static void Append(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
}
