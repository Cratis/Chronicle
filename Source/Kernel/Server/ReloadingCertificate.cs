// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
namespace Cratis.Chronicle.Server;

/// <summary>
/// Holds the TLS certificate the Chronicle listeners present and swaps it when the configured file changes on disk,
/// so a renewed certificate (for instance from cert-manager, mounted from a Kubernetes Secret) is picked up without a restart.
/// </summary>
/// <remarks>
/// The file is checked by a background refresher (never on a TLS handshake) rather with a file system watcher,
/// because watchers do not reliably see the atomic symlink swap Kubernetes uses to update mounted Secrets.
/// A change is detected by the SHA-256 of the file content, read through any symbolic links. The write time and length
/// of the path cannot be used: for a symbolic link they describe the link itself, and a Secret volume repoints a directory
/// link next to the keystore link instead of touching the keystore link, so they never change.
/// A file that cannot be read or parsed (for instance half-written) is reported and leaves the current certificate in place.
/// Replaced certificates are not disposed, because handshakes already in flight may still hold them.
/// </remarks>
internal sealed class ReloadingCertificate
{
    readonly Tls _tls;
    readonly Action<X509Certificate2>? _reloaded;
    readonly Action<Exception>? _failed;
    readonly object _lock = new();
    volatile X509Certificate2 _current;
    string? _loadedFrom;
    bool _unreadable;
    long _failures;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReloadingCertificate"/> class.
    /// </summary>
    /// <param name="tls">The <see cref="Tls"/> configuration the certificate came from.</param>
    /// <param name="initial">The certificate loaded at startup from <see cref="Tls.CertificatePath"/>.</param>
    /// <param name="reloaded">Called with the new certificate after a reload.</param>
    /// <param name="failed">Called with the error when the file could not be read, or a changed file could not be loaded.</param>
    internal ReloadingCertificate(
        Tls tls,
        X509Certificate2 initial,
        Action<X509Certificate2>? reloaded = null,
        Action<Exception>? failed = null)
    {
        _tls = tls;
        _current = initial;
        _reloaded = reloaded;
        _failed = failed;
        _loadedFrom = Read(out _)?.Stamp;
    }

    /// <summary>
    /// Gets the certificate to present. This only reads the current holder and never touches the file, so it is safe on the TLS handshake path.
    /// </summary>
    public X509Certificate2 Current => _current;

    /// <summary>
    /// Gets the number of times the file could not be read or a changed file could not be loaded.
    /// </summary>
    public long Failures => Interlocked.Read(ref _failures);

    /// <summary>
    /// Checks the file and swaps in the certificate it holds if it changed since it was last loaded.
    /// </summary>
    /// <remarks>
    /// Called from a background refresher, never from a handshake. A file that cannot be read is reported once per run of failures.
    /// </remarks>
    public void Refresh()
    {
        if (!Monitor.TryEnter(_lock))
        {
            return;
        }

        try
        {
            var read = Read(out var readError);
            if (read is null)
            {
                if (!_unreadable)
                {
                    _unreadable = true;
                    Report(readError!);
                }
                return;
            }

            _unreadable = false;
            if (read.Value.Stamp == _loadedFrom)
            {
                return;
            }

            var (stamp, content) = read.Value;

            try
            {
                var certificate = X509CertificateLoader.LoadPkcs12(content, _tls.CertificatePassword);
                _current = certificate;
                _loadedFrom = stamp;
                _reloaded?.Invoke(certificate);
            }
            catch (Exception ex) when (ex is IOException or CryptographicException or UnauthorizedAccessException)
            {
                // Remember the stamp so a broken file is reported once, not on every check; the next change is tried again.
                _loadedFrom = stamp;
                Report(ex);
            }
        }
        finally
        {
            Monitor.Exit(_lock);
        }
    }

    /// <summary>
    /// Reads the keystore and computes the stamp that identifies its content.
    /// </summary>
    /// <returns>The stamp and the bytes it was computed from, or null when the file cannot be read.</returns>
    (string Stamp, byte[] Content)? Read(out Exception? error)
    {
        error = null;
        return ReadCore(ref error);
    }

    (string Stamp, byte[] Content)? ReadCore(ref Exception? error)
    {
        try
        {
            // File.ReadAllBytes opens the path, so it follows any chain of symbolic links to the file that is actually served.
            // That matters for a Kubernetes Secret volume: the keystore is a link through ..data, and a renewal repoints
            // ..data at a new directory without touching the keystore link. The write time and length of a FileInfo for
            // that path describe the link itself and never change, so the content is what identifies a renewal.
            var content = File.ReadAllBytes(_tls.CertificatePath!);
            return (Convert.ToHexString(SHA256.HashData(content)), content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex;
            return null;
        }
    }

    void Report(Exception exception)
    {
        Interlocked.Increment(ref _failures);
        _failed?.Invoke(exception);
    }
}
