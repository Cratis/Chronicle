// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_KernelLoad.given;

public class a_kernel_load_with_pending_operations : Specification
{
    protected ManualTimeProvider _time;
    protected KernelLoad _load;
    Meter _meter;

    void Establish()
    {
        _meter = new Meter(nameof(a_kernel_load_with_pending_operations));
        _time = new ManualTimeProvider();
        _load = new KernelLoad(
            Options.Create(new ChronicleOptions { Overload = new() { MaxPendingCalls = 3 } }),
            NullLogger<KernelLoad>.Instance,
            _meter,
            _time);
    }

    void Destroy() => _meter.Dispose();

    protected PendingCall BeginPending(string method, string caller) =>
        ((IPendingCallTracker)_load).BeginPending("IObserver", "test-store", method, caller);

    private protected PendingOperationScrape.Sample[] Scrape() => PendingOperationScrape.Read(_meter);

    protected void FillExportSlots()
    {
        for (var index = 0; index < 32; index++)
        {
            BeginPending($"Method{index}", "observer");
        }

        Scrape();
    }
}
