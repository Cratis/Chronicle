// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ReadModels;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extensions for adding the Chronicle client services to an <see cref="IServiceCollection"/> for non-ASP.NET Core hosts.
/// </summary>
/// <remarks>
/// This extension is intended for use with worker services and other non-web hosts. For ASP.NET Core web applications,
/// use the <c language="csharp">AddCratisChronicleClient</c> extension in the <c language="csharp">Microsoft.AspNetCore.Builder</c> namespace instead,
/// which provides ASP.NET Core–specific defaults (HTTP header–based namespace resolution, HTTP context identity provider).
/// </remarks>
internal static class ChronicleClientServiceCollectionExtensions
{
    /// <summary>
    /// Add the Chronicle client services to the <see cref="IServiceCollection"/>.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <param name="chronicleBuilder">Optional <see cref="IChronicleBuilder"/> providing structural dependencies. When omitted, defaults are used.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddCratisChronicleClient(this IServiceCollection services, IChronicleBuilder? chronicleBuilder = null)
    {
        RegisterDefaultDependencies(services);
        services.AddEventSerializer();
        services.AddReactorSideEffectHandlers();
        services.AddChronicleOccurrenceLifecycle();

        services.AddSingleton(sp =>
        {
            if (chronicleBuilder?.NamespaceResolver is not null)
            {
                return chronicleBuilder.NamespaceResolver;
            }

            var options = sp.GetRequiredService<IOptions<ChronicleClientOptions>>().Value;
            var resolverType = options.EventStoreNamespaceResolverType ?? typeof(DefaultEventStoreNamespaceResolver);

            if (!typeof(IEventStoreNamespaceResolver).IsAssignableFrom(resolverType))
            {
                throw new InvalidOperationException($"Type '{resolverType.FullName}' must implement IEventStoreNamespaceResolver");
            }

            return (IEventStoreNamespaceResolver)ActivatorUtilities.CreateInstance(sp, resolverType);
        });

        services.AddSingleton<IChronicleClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<ChronicleClientOptions>>().Value;
            var connection = sp.GetService<IChronicleConnection>();

            var artifactsProvider = sp.GetRequiredService<IClientArtifactsProvider>();
            var identityProvider = chronicleBuilder?.IdentityProvider
                ?? sp.GetService<IIdentityProvider>()
                ?? new BaseIdentityProvider();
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

        services.AddSingleton<IHostedService>(sp => new ChronicleClientStartup(
            sp.GetRequiredService<IOptions<ChronicleClientOptions>>().Value,
            sp.GetRequiredService<IChronicleClient>(),
            sp.GetRequiredService<IHostEnvironment>(),
            sp.GetRequiredService<IHostApplicationLifetime>(),
            sp.GetRequiredService<ILogger<ChronicleClientStartup>>(),
            () => true));

        services.AddScopedEventStore(sp => sp.GetRequiredService<IOptions<ChronicleClientOptions>>().Value.EventStore);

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

    /// <summary>
    /// Registers awaitable and synchronous access to the configured event store in the current scope.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="eventStoreName">Resolves the configured event store name.</param>
    /// <returns>The service collection for continuation.</returns>
    internal static IServiceCollection AddScopedEventStore(this IServiceCollection services, Func<IServiceProvider, EventStoreName> eventStoreName)
    {
        services.AddScoped<IEventStoreAccessor>(sp =>
        {
            var name = eventStoreName(sp);
            var namespaceName = ObserverDeliveryContext.NamespaceFor(name) ?? sp.GetRequiredService<IEventStoreNamespaceResolver>().Resolve();

            // The client keys its own event stores on both the name and the namespace and builds each at most once,
            // so a second cache here only added a worse key: it left out the event store name, and being static it
            // was shared by every container in the process - so two containers resolving the same namespace got one
            // event store built from whichever of them resolved first. Passing the namespace rather than letting the
            // client resolve it again also stops the two from being able to disagree about which one this is. While an observer
            // delivery is running for this event store, the delivered namespace is used instead of the resolver answer.
            return new EventStoreAccessor(sp.GetRequiredService<IChronicleClient>(), name, namespaceName);
        });

        // Completes synchronously when warm; blocks only on a cold open, which callers can avoid by awaiting IEventStoreAccessor.GetEventStore().
        return services.AddScoped<IEventStore>(sp => sp.GetRequiredService<IEventStoreAccessor>().GetEventStore().GetAwaiter().GetResult());
    }

    static void RegisterDefaultDependencies(IServiceCollection services)
    {
        services.TryAddSingleton<IClientArtifactsActivator, ClientArtifactsActivator>();
    }

    sealed class KeyedActivitySource<T>(IServiceProvider serviceProvider, [ServiceKey] string? key = null) : IActivitySource<T>
    {
        public ActivitySource ActualSource { get; } = key is null
            ? new(typeof(T).FullName ?? typeof(T).Name)
            : serviceProvider.GetRequiredKeyedService<ActivitySource>(key);
    }
}
