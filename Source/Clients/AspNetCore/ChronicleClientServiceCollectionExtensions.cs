// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle;
using Cratis.Chronicle.AspNetCore;
using Cratis.Chronicle.AspNetCore.Identities;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.ReadModels;
using Cratis.Execution;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.AspNetCore.Builder;

/// <summary>
/// Extensions for adding the <see cref="IChronicleClient"/>.
/// </summary>
public static class ChronicleClientServiceCollectionExtensions
{
    /// <summary>
    /// Add the <see cref="IChronicleClient"/> to the services.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <param name="chronicleBuilder">Optional <see cref="IChronicleBuilder"/> providing structural dependencies. When omitted, defaults are used.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddCratisChronicleClient(this IServiceCollection services, IChronicleBuilder? chronicleBuilder = null)
    {
        services.AddEventSerializer();
        services.AddReactorSideEffectHandlers();
        services.AddChronicleOccurrenceLifecycle();
        services.AddHttpContextAccessor();
        services.AddOptions<ChronicleAspNetCoreOptions>()
            .Configure<IEnumerable<ChronicleTelemetryConfiguration>>((options, configurations) =>
            {
                foreach (var configuration in configurations)
                {
                    configuration.Configure(options.Telemetry);
                }
            });

        services.AddSingleton(sp =>
        {
            if (chronicleBuilder?.NamespaceResolver is not null)
            {
                return chronicleBuilder.NamespaceResolver;
            }

            var options = sp.GetRequiredService<IOptions<ChronicleAspNetCoreOptions>>().Value;
            var resolverType = options.EventStoreNamespaceResolverType ?? throw new InvalidOperationException("EventStoreNamespaceResolverType cannot be null");

            if (!typeof(IEventStoreNamespaceResolver).IsAssignableFrom(resolverType))
            {
                throw new InvalidOperationException($"Type '{resolverType.FullName}' must implement IEventStoreNamespaceResolver");
            }

            return (IEventStoreNamespaceResolver)ActivatorUtilities.CreateInstance(sp, resolverType);
        });
        services.AddSingleton<IChronicleClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<ChronicleAspNetCoreOptions>>().Value;
            IChronicleConnection? connection = null;
            try
            {
                connection = sp.GetService<IChronicleConnection>();
            }
            catch { }

            var artifactsProvider = sp.GetRequiredService<IClientArtifactsProvider>();
            var identityProvider = chronicleBuilder?.IdentityProvider ?? new IdentityProvider(
                sp.GetRequiredService<IHttpContextAccessor>(),
                sp.GetRequiredService<ILogger<IdentityProvider>>());
            var namespaceResolver = sp.GetRequiredService<IEventStoreNamespaceResolver>();
            var correlationIdAccessor = sp.GetRequiredService<ICorrelationIdAccessor>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            var namingPolicy = chronicleBuilder?.NamingPolicy ?? new DefaultNamingPolicy();

            if (connection is null)
            {
                return new ChronicleClient(options, artifactsProvider, sp, identityProvider, correlationIdAccessor, namespaceResolver, loggerFactory, namingPolicy);
            }

            return new ChronicleClient(connection, options, artifactsProvider, sp, identityProvider, correlationIdAccessor, namespaceResolver, loggerFactory, namingPolicy);
        });

        services.AddSingleton<ChronicleUseMarker>();
        services.AddSingleton<IHostedService>(CreateStartup);

        services.AddScopedEventStore(sp => sp.GetRequiredService<IOptions<ChronicleAspNetCoreOptions>>().Value.EventStore);

        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().Constraints);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().EventLog);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().EventTypes);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().Reactors);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().Reducers);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().Projections);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().ReadModels);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().GetDecisionReads());
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().PII);
        services.AddScoped(sp => sp.GetRequiredService<IEventStore>().EventSources);

        services.AddSingleton(_ => chronicleBuilder?.ClientArtifactsProvider ?? DefaultClientArtifactsProvider.Default);
        services.AddSingleton(_ => chronicleBuilder?.NamingPolicy ?? new DefaultNamingPolicy());
        services.AddSingleton(_ => chronicleBuilder?.CorrelationIdAccessor ?? new CorrelationIdAccessor());
        services.AddNamedActivitySource(ClientActivity.SourceName);

        for (var index = services.Count - 1; index >= 0; index--)
        {
            var descriptor = services[index];
            if (descriptor.ServiceType == typeof(IActivitySource<>) &&
                Equals(descriptor.ServiceKey, ClientActivity.SourceName))
            {
                services.RemoveAt(index);
                break;
            }
        }

        services.AddKeyedSingleton(typeof(IActivitySource<>), ClientActivity.SourceName, typeof(KeyedActivitySource<>));

        return services.ConfigureChronicleClientServices();
    }

    static ChronicleClientStartup CreateStartup(IServiceProvider sp)
    {
        var options = sp.GetRequiredService<IOptions<ChronicleAspNetCoreOptions>>().Value;
        var marker = sp.GetRequiredService<ChronicleUseMarker>();
        var diagnostics = new ChronicleAspNetCoreStartupDiagnostics(
            marker,
            sp.GetRequiredService<IEventStoreNamespaceResolver>(),
            options.NamespaceHttpHeader);

        return new ChronicleClientStartup(
            options,
            sp.GetRequiredService<IChronicleClient>(),
            sp.GetRequiredService<IHostEnvironment>(),
            sp.GetRequiredService<IHostApplicationLifetime>(),
            sp.GetRequiredService<ILogger<ChronicleClientStartup>>(),
            () => true,
            diagnostics.Report);
    }

    sealed class KeyedActivitySource<T>(IServiceProvider serviceProvider, [ServiceKey] string? key = null) : IActivitySource<T>
    {
        public ActivitySource ActualSource { get; } = key is null
            ? new(typeof(T).FullName ?? typeof(T).Name)
            : serviceProvider.GetRequiredKeyedService<ActivitySource>(key);
    }
}
