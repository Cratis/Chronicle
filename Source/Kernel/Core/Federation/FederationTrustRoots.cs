// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Reads the certificates of authority roots a kernel trusts from files, and again when a file changes.
/// </summary>
public static class FederationTrustRoots
{
    static readonly ConcurrentDictionary<string, (DateTime Stamp, long Length, X509Certificate2 Certificate)> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads a root certificate, as PEM or DER.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The certificate, or null when the file is missing or holds no certificate.</returns>
    public static X509Certificate2? Load(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return null;
        }

        var info = new FileInfo(path);
        if (_cache.TryGetValue(path, out var cached) && cached.Stamp == info.LastWriteTimeUtc && cached.Length == info.Length)
        {
            return cached.Certificate;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            var text = System.Text.Encoding.ASCII.GetString(bytes);
            var certificate = text.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal)
                ? X509Certificate2.CreateFromPem(text)
                : X509CertificateLoader.LoadCertificate(bytes);
            _cache[path] = (info.LastWriteTimeUtc, info.Length, certificate);
            return certificate;
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
