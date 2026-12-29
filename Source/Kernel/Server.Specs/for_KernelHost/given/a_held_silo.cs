// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.Clustering;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Server.Authentication;
using Cratis.Chronicle.Server.given;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.SingleWriter;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.SingleWriter;
using Cratis.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Storage;

namespace Cratis.Chronicle.Server.for_KernelHost.given;

public class a_held_silo : Specification
{
    protected WebApplication _app;
    protected Task _start;
    protected HttpClient _client;
    protected CancellationTokenSource _startup;
    protected int _mainPort;
    protected int _healthPort;
    internal held_active_stage _hold;
    protected virtual bool AuthenticationEnabled => false;
    protected virtual bool EnforceStoreEntitlements => false;
    protected virtual bool ControllersBeforeSilo => false;
    protected virtual bool ConcurrentStartup => false;
    protected virtual bool DiscoverConventions => false;
    protected virtual bool Standby => false;
    protected ISingleWriterLeaseStorage _leaseStorage;
    protected volatile bool _leaseFree;
    protected readonly TaskCompletionSource _leaseContended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ListenOptions _mainListener;
    ListenOptions _healthListener;

    void Establish()
    {
        _startup = new();
        _hold = new();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0, listen =>
            {
                listen.Protocols = HttpProtocols.Http2;
                _mainListener = listen;
            });
            options.Listen(IPAddress.Loopback, 0, listen =>
            {
                listen.Protocols = HttpProtocols.Http1;
                _healthListener = listen;
            });
        });
        if (DiscoverConventions)
        {
            builder.Services.AddBindingsByConvention().AddSelfBindings();
            builder.Services.Any(_ => _.ServiceType == typeof(DataProtectionKeyRingWarmup)).ShouldBeFalse();
        }

        if (ControllersBeforeSilo) builder.Services.AddControllers();
        builder.Services.Configure<HostOptions>(options => options.ServicesStartConcurrently = ConcurrentStartup);
        var systemStorage = new Storage.InMemory.SystemStorage();
        var storage = Substitute.For<IStorage>();
        storage.System.Returns(systemStorage);
        builder.Host.UseOrleans(silo => ConfigureSilo(silo, storage));
        if (Standby) RegisterContendedLease(builder.Services);
        builder.Services.AddSingleton<ILifecycleParticipant<ISiloLifecycle>>(_hold);

        // The lease lifetime keeps the first renewal (TTL/3) and the stop deadline (TTL/2) well beyond the held phase,
        // so a slow renewal under parallel load cannot stop the host mid-specification, while the retry interval
        // (TTL/10) stays short enough for a quick takeover.
        var chronicleOptions = new ChronicleOptions
        {
            Storage = new Configuration.Storage { Type = StorageType.InMemory },
            Clustering = new Clustering { SingleWriterLease = new SingleWriterLease { Standby = Standby, Ttl = TimeSpan.FromSeconds(15) } },
            Authentication = new Configuration.Authentication { Enabled = AuthenticationEnabled, EnforceStoreEntitlements = EnforceStoreEntitlements, Authority = "https://identity.example" }
        };
        builder.Services.AddSingleton(Options.Create(chronicleOptions));
        builder.Services.AddSingleton<ISystemStorage>(systemStorage);
        if (!ControllersBeforeSilo) builder.Services.AddControllers();
        builder.Services.AddChronicleAuthentication(chronicleOptions);
        if (DiscoverConventions)
        {
            builder.Services.AddChronicleDataProtection();
            builder.Services.AddChronicleDataProtection();
        }
        builder.Services.AddSingleton<IInitialAdminSetupTokens, InitialAdminSetupTokens>();
        builder.Services.AddSingleton(Substitute.For<IAdministratorPrivileges>());
        builder.Services.AddSingleton(Substitute.For<IStoreEntitlementsCache>());
        var kernelProjectionRetries = Substitute.For<IKernelProjectionRegistrationRetries>();
        kernelProjectionRetries.Pending.Returns([]);
        builder.Services.AddSingleton(kernelProjectionRetries);
        builder.Services.UseDeferredSiloStart();
        _app = builder.Build();
        _app.Use(async (context, next) =>
        {
            // Only the request policy needs the ports, which are assigned by Kestrel after the startup options are created.
            var listenerOptions = new ChronicleOptions { Port = _mainPort, Health = new Health { Port = _healthPort, Exclusive = true } };
            if (HealthOnlyPortPolicy.ShouldReject(listenerOptions, context.Connection.LocalPort, context.Request.Path))
            {
                context.Response.StatusCode = 404;
                return;
            }

            await next(context);
        });
        _app.UseMiddleware<KernelStartupGate>();
        _app.MapKernelHealthChecks("/health");
        _app.MapGet("/workbench", () => "workbench");
    }

    protected async Task StartHeld()
    {
        BeginStartup();
        await WaitForActive();
        CaptureBoundListeners();
    }

    protected void BeginStartup()
    {
        _hold.Diagnostics.Record("host StartAsync invoked");
        _start = _app.StartAsync(_startup.Token);
        _hold.Diagnostics.ObserveStartup(_start);
    }

    protected Task WaitForActive() => _hold.Diagnostics.WaitForActive(_start, _hold, _startup.Token);

    protected Task WaitForStandby() => _hold.Diagnostics.WaitFor("refused lease attempt", _leaseContended.Task, _start, _hold, _startup.Token);

    protected void CaptureBoundListeners()
    {
        // Both the Active hold and the standby lease attempt happen after Kestrel binds.
        _mainPort = _mainListener.IPEndPoint!.Port;
        _healthPort = _healthListener.IPEndPoint!.Port;
        _client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{_healthPort}"), Timeout = TimeSpan.FromSeconds(10) };
    }

    async Task Destroy()
    {
        await _startup.CancelAsync();
        _hold.Release.TrySetResult();
        try
        {
            if (_start is not null) await _start.WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (OperationCanceledException)
        {
            // Cancellation during the Active stage is an orderly requested stop.
        }
        catch (Exception) when (!_hold.Entered.Task.IsCompleted)
        {
            // The wait for the Active stage has already reported why startup failed.
        }
        finally
        {
            await Stop();
            await _app.DisposeAsync();
            _client?.Dispose();
            _startup.Dispose();
        }
    }

    async Task Stop()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            await _app.StopAsync(timeout.Token);
        }
        catch (Exception) when (!_hold.Entered.Task.IsCompleted)
        {
            // Orleans refuses to stop a silo that never ran, which would hide why it never ran.
        }
    }

    void ConfigureSilo(ISiloBuilder silo, IStorage storage)
    {
        // Orleans needs its ports before it binds: localhost clustering advertises a silo port and gateway port 0 disables the gateway.
        silo
            .UseLocalhostClustering(LoopbackPorts.Take(), LoopbackPorts.Take(), serviceId: Guid.NewGuid().ToString(), clusterId: Guid.NewGuid().ToString())
            .Services.AddKeyedSingleton<IGrainStorage>(WellKnownGrainStorageProviders.DataProtectionKeys, (_, _) => new DataProtectionKeysStorageProvider(storage));
        silo.Services.AddSingleton(_hold.Diagnostics);
        silo.Services.AddSingleton<SiloLifecycleSubject, diagnostic_silo_lifecycle>();
        if (Standby) silo.AddSingleWriterLease();
    }

    void RegisterContendedLease(IServiceCollection services)
    {
        // Another kernel holds the lease until the specification frees it.
        _leaseStorage = Substitute.For<ISingleWriterLeaseStorage>();
        var holder = new SingleWriterLeaseHolder(new("current-kernel"), "current", "1", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(5));
        _leaseStorage.TryAcquire(Arg.Any<SingleWriterLeaseClaim>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (_leaseFree)
                {
                    _hold.Diagnostics.Record("lease attempt granted");
                    return Task.FromResult(new SingleWriterLeaseAttempt(true, null));
                }

                // The kernel is waiting for the lease by the time it asks for it, and it only asks once its listeners
                // are bound - so a refused attempt is the fact that the kernel is in standby.
                _hold.Diagnostics.Record("lease attempt refused");
                _leaseContended.TrySetResult();
                return Task.FromResult(new SingleWriterLeaseAttempt(false, holder));
            });
        _leaseStorage.Renew(Arg.Any<SingleWriterLeaseOwner>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(true);
        services.AddSingleton(_leaseStorage);
        services.AddSingleton(Substitute.For<IShutdownDrainBudget>());
        services.AddSingleton(Substitute.For<ISingleWriterLeaseFailFast>());
    }
}
