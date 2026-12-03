// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;
using Cratis.Metrics;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Orleans.Hosting;

/// <summary>
/// Extension methods for Chronicle meters.
/// </summary>
public static class ChronicleMetersExtensions
{
    /// <summary>
    /// Adds the Chronicle meters to the <see cref="IServiceCollection"/>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    /// <returns>The <see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddChronicleMeters(this IServiceCollection services)
    {
        services.AddNamedMeter(WellKnown.MeterName);

        // Self-binding can register MetricSet by type, but DI cannot call its internal constructor.
        services.RemoveAll<MetricSet>();
        services.AddSingleton(serviceProvider => new MetricSet(
            serviceProvider.GetRequiredKeyedService<IMeter<ObserverStateGrainStorageProvider>>(WellKnown.MeterName).ActualMeter,
            serviceProvider.GetRequiredService<IOptions<ChronicleOptions>>().Value.Telemetry.MetricNames));
        services.TryAddSingleton<ISubscriberCallTelemetry>(serviceProvider => new SubscriberCallTelemetry(
            serviceProvider.GetRequiredKeyedService<IMeter<Observer>>(WellKnown.MeterName).ActualMeter));
        services.TryAddSingleton<StartupMetrics>();
        services.AddNamedActivitySource(WellKnown.MeterName);

        for (var index = services.Count - 1; index >= 0; index--)
        {
            var descriptor = services[index];
            if (descriptor.ServiceType == typeof(IActivitySource<>) &&
                Equals(descriptor.ServiceKey, WellKnown.MeterName))
            {
                services.RemoveAt(index);
                break;
            }
        }

        services.AddKeyedSingleton(typeof(IActivitySource<>), WellKnown.MeterName, typeof(KeyedActivitySource<>));
        return services;
    }

    sealed class KeyedActivitySource<T>(IServiceProvider serviceProvider, [ServiceKey] string? key = null) : IActivitySource<T>
    {
        public ActivitySource ActualSource { get; } = key is null
            ? new(typeof(T).FullName ?? typeof(T).Name)
            : serviceProvider.GetRequiredKeyedService<ActivitySource>(key);
    }
}
