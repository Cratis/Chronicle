// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Services;

/// <summary>
/// Reduces caller-supplied values to a short fingerprint that is safe to log: it correlates the entries of one caller or
/// connection without revealing an email address, an identifier or anything else the caller chose.
/// </summary>
internal static class RefusalFingerprint
{
    /// <summary>
    /// Gets the fingerprint of a value.
    /// </summary>
    /// <param name="value">The value, if any.</param>
    /// <returns>Eight hexadecimal characters, or "none" when there is no value.</returns>
    internal static string Of(string? value) =>
        string.IsNullOrEmpty(value) ? "none" : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0, 4));
}
