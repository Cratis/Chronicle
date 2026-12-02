// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Memory;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_KernelHostedServices.given;

public class a_silo_with_memory_metrics : the_kernel_services
{
    protected const string MemoryPrefix = "cratis.chronicle.memory.";
    protected const string BudgetPrefix = MemoryPrefix + "budget.";
    protected ServiceProvider _provider;
    protected Meter _meter;

    void Establish()
    {
        // Keep the actual registration and its dependencies, without constructing unrelated silo participants.
        var otherParticipants = _services.Where(descriptor =>
            descriptor.ServiceType == typeof(ILifecycleParticipant<ISiloLifecycle>) &&
            descriptor.ImplementationType?.Name != "ProcessMemoryMetricsStartup").ToArray();
        foreach (var descriptor in otherParticipants)
        {
            _services.Remove(descriptor);
        }

        _provider = _services.BuildServiceProvider();
        _meter = _provider.GetRequiredKeyedService<IMeter<MemoryBudget>>(WellKnown.MeterName).ActualMeter;
    }

    async Task Destroy()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }
    }

    protected Task StartSilo()
    {
        var lifecycle = Substitute.For<ISiloLifecycle>();
        var subscriptions = new List<(int Stage, ILifecycleObserver Observer)>();
        lifecycle.Subscribe(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<ILifecycleObserver>())
            .Returns(call =>
            {
                subscriptions.Add((call.Arg<int>(), call.Arg<ILifecycleObserver>()));
                return Substitute.For<IDisposable>();
            });
        _provider.GetServices<ILifecycleParticipant<ISiloLifecycle>>().Single().Participate(lifecycle);
        var subscription = subscriptions.Single();
        subscription.Stage.ShouldEqual(ServiceLifecycleStage.First);
        return subscription.Observer.OnStart(CancellationToken.None);
    }

    protected MeterListener ListenForMemoryInstruments(List<Instrument> publications) => new()
    {
        InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name.StartsWith(MemoryPrefix, StringComparison.Ordinal))
            {
                publications.Add(instrument);
                listener.EnableMeasurementEvents(instrument);
            }
        }
    };
}
