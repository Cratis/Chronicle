// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Holds the authorities stored alongside the local TLS certificate, retaining the last good bundle during failed reloads.
/// The bundle is loaded by <see cref="Refresh"/> from a background refresher; <see cref="For"/> only reads the published snapshot, so a TLS handshake never does file I/O.
/// </summary>
/// <param name="tls">The TLS configuration the certificates came from.</param>
/// <param name="timeProvider">The clock for retry intervals.</param>
/// <param name="logger">The kernel logger.</param>
/// <param name="load">The PKCS#12 bundle reader, or null to read the configured file directly.</param>
internal sealed class ClusterCertificateAuthorities(
    Tls tls,
    TimeProvider timeProvider,
    ILogger<Kernel> logger,
    Func<string, string?, X509Certificate2Collection>? load = null)
{
    static readonly TimeSpan _retryInterval = TimeSpan.FromSeconds(5);

    readonly Lock _lock = new();
    readonly Dictionary<string, long> _failedAttempts = [];
    readonly Func<string, string?, X509Certificate2Collection> _load = load ??
        ((path, password) => X509CertificateLoader.LoadPkcs12CollectionFromFile(path, password));

    string? _loadedStamp;
    volatile X509Certificate2Collection _authorities = [];

    /// <summary>
    /// Gets the bundle to use for validation. Chain and certificate validity are checked by the peer validator.
    /// </summary>
    /// <returns>The last successfully loaded bundle, or an empty bundle if there has been no successful load. It must not be modified.</returns>
    internal X509Certificate2Collection For() => _authorities;

    /// <summary>
    /// Loads the bundle if the certificate presented changed since it was last loaded, unless a recent attempt for it failed.
    /// </summary>
    /// <param name="current">The certificate currently presented.</param>
    internal void Refresh(X509Certificate2 current)
    {
        var stamp = current.Thumbprint;
        lock (_lock)
        {
            if (stamp != _loadedStamp && RetryIsDue(stamp))
            {
                Reload(stamp);
            }
        }
    }

    bool RetryIsDue(string stamp) => !_failedAttempts.TryGetValue(stamp, out var failedAt) ||
        timeProvider.GetElapsedTime(failedAt) >= _retryInterval;

    void Reload(string stamp)
    {
        var path = tls.CertificatePath;
        try
        {
            _authorities = string.IsNullOrEmpty(path) ? [] : ReadAuthorities(path, stamp);
            _loadedStamp = stamp;
        }
        catch (Exception ex) when (ex is IOException or CryptographicException or UnauthorizedAccessException)
        {
            // A configured path that is temporarily missing is a failure, not an empty bundle.
            var failedAt = timeProvider.GetTimestamp();
            if (_failedAttempts.TryAdd(stamp, failedAt))
            {
                logger.ClusterCertificateAuthoritiesLoadFailed(path, ex.Message);
            }
            else
            {
                _failedAttempts[stamp] = failedAt;
            }
        }
    }

    X509Certificate2Collection ReadAuthorities(string path, string stamp) =>
        [.. _load(path, tls.CertificatePassword).OfType<X509Certificate2>().Where(candidate => candidate.Thumbprint != stamp)];
}
