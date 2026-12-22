// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Server.for_KernelHostComposition;

public class when_dispatching_a_kernel_query : Specification
{
    WebApplication _application;
    QueryResult _result;

    void Establish()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Host.AddCratisArc(KernelHostComposition.ConfigureArc);
        builder.Services.AddSingleton(Substitute.For<IStorage>());
        _application = builder.Build();
    }

    async Task Because()
    {
        await using var scope = _application.Services.CreateAsyncScope();
        _result = await scope.ServiceProvider.GetRequiredService<IQueryPipeline>().Perform(
            $"{typeof(AdminPasswordStatus).FullName}.{nameof(AdminPasswordStatus.GetStatus)}",
            QueryArguments.Empty,
            Paging.NotPaged,
            Sorting.None,
            scope.ServiceProvider,
            TestContext.Current.CancellationToken);
    }

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_admin_setup_status() => _result.Data.ShouldEqual(new AdminPasswordStatus(false, null, string.Empty));

    Task Destroy() => _application.DisposeAsync().AsTask();
}
