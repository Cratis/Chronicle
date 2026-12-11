// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Produces stable names and identifier keys for synthetic definitions and entities.
/// </summary>
internal static class ShapeIdentifiers
{
    /// <summary>
    /// Formats a numbered synthetic name.
    /// </summary>
    /// <param name="kind">The identifier prefix.</param>
    /// <param name="index">The zero-based index.</param>
    /// <returns>The invariant name.</returns>
    internal static string Name(string kind, int index) => string.Create(CultureInfo.InvariantCulture, $"{kind}-{index:D4}");

    /// <summary>
    /// Uses the first sixteen bytes of a name's SHA-256 hash as an identifier.
    /// </summary>
    /// <param name="name">The name to hash.</param>
    /// <returns>The stable identifier.</returns>
    internal static Guid GuidFrom(string name)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(name), hash);
        return new Guid(hash[..16]);
    }
}
