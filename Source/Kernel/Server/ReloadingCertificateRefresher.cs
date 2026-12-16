// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Refreshes a <see cref="ReloadingCertificate"/> on a timer and reports how close the served certificate is to expiry,
/// so none of that work happens on a TLS handshake.
/// </summary>
/// <remarks>
/// The loop never ends on an error: every exception from a refresh is logged and the next tick tries again.
/// The expiry gauge only reads the volatile current certificate, it does no I/O.
/// </remarks>
internal sealed class ReloadingCertificateRefresher : BackgroundService
{
    /// <summary>
    /// How long before expiry the certificate is reported as expiring.
    /// </summary>
    internal static readonly TimeSpan ExpiryWarningWindow = TimeSpan.FromDays(14);

    readonly ReloadingCertificate _certificate;
    readonly TimeSpan _interval;
    readonly TimeProvider _timeProvider;
    readonly ILogger<Kernel> _logger;
    readonly IReadOnlyList<Action<X509Certificate2>> _afterRefresh;
    DateTimeOffset _lastWarningReport = DateTimeOffset.MinValue;
    DateTimeOffset _lastExpiredReport = DateTimeOffset.MinValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReloadingCertificateRefresher"/> class.
    /// </summary>
    /// <param name="certificate">The <see cref="ReloadingCertificate"/> to refresh.</param>
    /// <param name="interval">The time between two refreshes.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
    /// <param name="logger">The <see cref="ILogger{Kernel}"/>.</param>
    /// <param name="afterRefresh">Work to run right after each refresh with the freshly swapped certificate, such as loading the authorities that belong to it. Each runs even if another fails.</param>
    /// <param name="meter">Optional <see cref="Meter"/> to publish the expiry and failure instruments on.</param>
    internal ReloadingCertificateRefresher(
        ReloadingCertificate certificate,
        TimeSpan interval,
        TimeProvider timeProvider,
        ILogger<Kernel> logger,
        IReadOnlyList<Action<X509Certificate2>>? afterRefresh = null,
        Meter? meter = null)
    {
        _certificate = certificate;
        _interval = interval;
        _timeProvider = timeProvider;
        _logger = logger;
        _afterRefresh = afterRefresh ?? [];

        meter?.CreateObservableGauge(
            WellKnownMetricNames.TlsCertificateExpiry,
            () => (new DateTimeOffset(_certificate.Current.NotAfter) - _timeProvider.GetUtcNow()).TotalSeconds,
            WellKnownMetricNames.TlsCertificateExpiryUnit);
        meter?.CreateObservableCounter(
            WellKnownMetricNames.TlsCertificateReloadFailures,
            () => _certificate.Failures,
            WellKnownMetricNames.TlsCertificateReloadFailuresUnit);
    }

    /// <summary>
    /// Runs one refresh and expiry check. Never throws except to signal cancellation.
    /// </summary>
    internal void Tick()
    {
        Guarded(_certificate.Refresh);
        foreach (var work in _afterRefresh)
        {
            Guarded(() => work(_certificate.Current));
        }

        Guarded(ReportExpiry);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval, _timeProvider);
        Tick();
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                Tick();
            }
        }
        catch (OperationCanceledException)
        {
            // Stopping.
        }
    }

    void Guarded(Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            try
            {
                _logger.TlsCertificateRefreshFailed(ex);
            }
            catch
            {
                // Logging must never end the loop either.
            }
        }
    }

    void ReportExpiry()
    {
        var certificate = _certificate.Current;
        var notAfter = new DateTimeOffset(certificate.NotAfter);
        var now = _timeProvider.GetUtcNow();
        var remaining = notAfter - now;
        if (remaining > ExpiryWarningWindow)
        {
            return;
        }

        // Expiry is throttled apart from the warning, so a warning never delays the first error.
        if (remaining <= TimeSpan.Zero)
        {
            if (now - _lastExpiredReport >= TimeSpan.FromDays(1))
            {
                _lastExpiredReport = now;
                _logger.TlsCertificateExpired(certificate.Subject, notAfter);
            }
        }
        else if (now - _lastWarningReport >= TimeSpan.FromDays(1))
        {
            _lastWarningReport = now;
            _logger.TlsCertificateExpiring(certificate.Subject, notAfter, (int)Math.Ceiling(remaining.TotalDays));
        }
    }
}
