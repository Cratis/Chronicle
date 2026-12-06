// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Services;

/// <summary>
/// Produces a short HMAC-SHA256 fingerprint of a caller-supplied value using a randomly generated per-process key.
/// Entries can be correlated within one process, but guesses cannot be checked offline without the key.
/// </summary>
internal static class RefusalFingerprint
{
    static readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    /// <summary>
    /// Gets the fingerprint of a value.
    /// </summary>
    /// <param name="value">The value, if any.</param>
    /// <returns>Eight hexadecimal characters, or "none" when there is no value.</returns>
    internal static string Of(string? value) =>
        string.IsNullOrEmpty(value) ? "none" : Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)).AsSpan(0, 4));
}
