// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Diagnostics;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_observing_the_expiry_gauge : given.a_refresher
{
    double? _seconds;

    void Because()
    {
        using var meter = new Meter("chronicle-test-" + Guid.NewGuid().ToString("N"));
        using var refresher = new ReloadingCertificateRefresher(_reloading, TimeSpan.FromSeconds(30), TimeProvider.System, _logger, meter: meter);
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter == meter && instrument.Name == WellKnownMetricNames.TlsCertificateExpiry)
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, measurement, _, _) => _seconds = measurement);
        listener.Start();
        listener.RecordObservableInstruments();
    }

    [Fact] void should_report_the_seconds_until_expiry() => _seconds.ShouldBeGreaterThan(4 * 24 * 3600d);
    [Fact] void should_report_less_than_five_days() => _seconds.ShouldBeLessThan(5 * 24 * 3600d);
}
