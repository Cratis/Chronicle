// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Builder;

namespace Cratis.Chronicle.Server.for_KernelHostedServices.given;

public class an_unstarted_kernel_application : the_kernel_services
{
    protected WebApplication _app;

    IServiceProvider? _previous;

    protected virtual void ConfigureServices()
    {
    }

    void Establish()
    {
        _previous = SystemStoreGuard.InProcessServices;
        SystemStoreGuard.InProcessServices = null;
        ConfigureServices();
        _app = _builder.Build();
        _app.UseRouting();
    }

    async Task Destroy()
    {
        try
        {
            await _app.DisposeAsync();
        }
        finally
        {
            SystemStoreGuard.InProcessServices = _previous;
        }
    }
}
