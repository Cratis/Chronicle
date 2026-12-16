// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Server.given;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Server.for_KernelHealthEndpoints.given;

public class a_kernel_host_with_health_endpoints : Specification
{
    protected HttpStatusCode _statusCode;
    protected string _body;

    /// <summary>
    /// Requests a health path over HTTP from a started kernel whose load is overloaded and whose dependencies are healthy.
    /// </summary>
    /// <param name="path">The health path to request.</param>
    /// <param name="stopping">Whether the host has been asked to stop before the request.</param>
    /// <returns>A task representing the request.</returns>
    protected async Task RequestWhileOverloaded(string path, bool stopping)
    {
        using var started = new CancellationTokenSource();
        using var stopRequested = new CancellationTokenSource();
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Returns(started.Token);
        lifetime.ApplicationStopping.Returns(stopRequested.Token);
        await started.CancelAsync();
        if (stopping) await stopRequested.CancelAsync();

        var load = Substitute.For<IKernelLoad>();
        load.Status.Returns(KernelLoadStatus.Degraded);
        load.Reasons.Returns(["The oldest call to IProjectionsManager has been waiting too long"]);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(startup_state.For(lifetime));
        builder.Services.AddSingleton(load);
        builder.Services.AddHealthChecks()
            .AddCheck<KernelReadinessHealthCheck>("kernel-ready", tags: ["ready"])
            .AddCheck<KernelOverloadHealthCheck>(KernelHealthResponseWriter.OverloadCheckName, tags: ["ready"]);
        await using var app = builder.Build();
        app.MapKernelHealthChecks("/health");
        await app.StartAsync();

        using var response = await app.GetTestClient().GetAsync(path);
        _statusCode = response.StatusCode;
        _body = await response.Content.ReadAsStringAsync();
        await app.StopAsync();
    }
}
