// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Setup;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Composes the standalone kernel's Arc runtime, listener-first silo startup and health endpoints.
/// </summary>
internal static class KernelHostComposition
{
    /// <summary>
    /// Enables the kernel's Arc commands and queries in the standalone host.
    /// </summary>
    /// <param name="options">The host's Arc options.</param>
    internal static void ConfigureArc(ArcOptions options)
    {
        options.Artifacts.Include(typeof(WellKnownServices).Assembly);
        options.GeneratedApis.RoutePrefix = "api";
        options.GeneratedApis.SegmentsToSkipForRoute = 2;
    }

    /// <summary>
    /// Defers the Orleans hosted service until listeners bind and registers kernel readiness.
    /// </summary>
    /// <param name="services">The host services.</param>
    /// <exception cref="InvalidOperationException">There is not exactly one Orleans silo hosted service.</exception>
    internal static void UseDeferredSiloStart(this IServiceCollection services)
    {
        var descriptors = services.Where(_ => _.ServiceType == typeof(IHostedService)
            && _.ImplementationType?.FullName == "Orleans.Hosting.SiloHostedService").ToArray();
        if (descriptors.Length != 1)
        {
            throw new InvalidOperationException($"Expected exactly one Orleans silo hosted service, found {descriptors.Length}.");
        }

        services.DeferChronicleDataProtectionWarmup();
        var descriptor = descriptors[0];

        // Keep its position: the web host must still stop before the silo.
        services[services.IndexOf(descriptor)] = ServiceDescriptor.Singleton<IHostedService>(provider =>
        {
            var warmups = provider.GetServices<DataProtectionKeyRingWarmup>().ToArray();
            foreach (var warmup in warmups) warmup.DeferToSiloStart();
            return new DeferredSiloStart(
                (IHostedService)ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!),
                provider.GetRequiredService<ILogger<Kernel>>(),
                warmups);
        });
        services.AddSingleton<KernelStartupState>();
        services.TryAddSingleton<IKernelLoad, KernelLoad>();
        services.AddHealthChecks()
            .AddCheck<KernelReadinessHealthCheck>("kernel-ready", tags: ["ready"])
            .AddCheck<KernelProjectionsRegistrationHealthCheck>("kernel-projections-registration", tags: ["ready"])
            .AddCheck<KernelOverloadHealthCheck>(KernelHealthResponseWriter.OverloadCheckName, tags: ["ready"]);
    }

    /// <summary>
    /// Registers storage authorization diagnostics as a readiness check.
    /// </summary>
    /// <param name="services">The host services.</param>
    internal static void AddStorageAuthorizationHealthCheck(this IServiceCollection services) =>
        services.AddHealthChecks().AddCheck<StorageAuthorizationHealthCheck>("storage-authorization", tags: ["ready"]);

    /// <summary>
    /// Maps readiness checks at the configured endpoint and its ready subpath, and liveness without checks.
    /// Readiness reports "Standby" while a standby kernel waits for the single-writer lease.
    /// </summary>
    /// <param name="app">The kernel web application.</param>
    /// <param name="endpoint">The configured health endpoint.</param>
    internal static void MapKernelHealthChecks(this WebApplication app, string endpoint)
    {
        var path = endpoint.Trim().TrimEnd('/');
        if (path.StartsWith('/')) path = path[1..];
        var prefix = path.Length == 0 ? string.Empty : $"/{path}";
        var readiness = new HealthCheckOptions { ResponseWriter = KernelHealthResponseWriter.Write };
        app.MapHealthChecks(prefix.Length == 0 ? "/" : prefix, readiness).AllowAnonymous();
        app.MapHealthChecks($"{prefix}/ready", readiness).AllowAnonymous();
        app.MapHealthChecks($"{prefix}/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
    }
}
