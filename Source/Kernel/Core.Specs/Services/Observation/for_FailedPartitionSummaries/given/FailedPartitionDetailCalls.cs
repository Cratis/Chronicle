// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Queries;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Services.Observation.for_FailedPartitionSummaries.given;

internal static class FailedPartitionDetailCalls
{
    internal static async Task<QueryResult> Arc(IStorage storage, string store, string @namespace, Guid id, IServiceProvider caller)
    {
        await using var scenario = new QueryScenario<FailedPartitionDetail>();
        scenario.Services.AddSingleton(storage);
        scenario.Services.AddSingleton(caller.GetRequiredService<IHttpContextAccessor>());
        scenario.Services.AddSingleton(caller.GetRequiredService<IAuthorizationDecisions>());
        if (caller.GetService<IOptions<ChronicleOptions>>() is { } options) scenario.Services.AddSingleton(options);
        if (caller.GetService<ISystemStoreAccess>() is { } systemAccess) scenario.Services.AddSingleton(systemAccess);
        if (caller.GetService<IAdministratorAuthorization>() is { } administrator) scenario.Services.AddSingleton(administrator);
        var filter = new SystemStoreQueryFilter();
        scenario.Services.AddSingleton<IInstancesOf<IQueryFilter>>(new KnownInstancesOf<IQueryFilter>([filter]));
        scenario.Services.AddSingleton<IInstancesOf<IAuthorizationQueryFilter>>(new KnownInstancesOf<IAuthorizationQueryFilter>([filter]));

        return await scenario.Perform(nameof(FailedPartitionDetail.GetFailedPartitionDetail), new()
        {
            ["eventStore"] = store,
            ["namespace"] = @namespace,
            ["id"] = id.ToString()
        });
    }

    internal static Task<Contracts.Queries.QueryResult<Contracts.Observation.FailedPartitionDetailResponse>> Grpc(
        IStorage storage, string store, string @namespace, Guid id, CallContext caller) =>
        new FailedPartitionSummaries(storage, NamespaceCasingContext.Create(), NullLogger<FailedPartitionSummaries>.Instance)
            .GetFailedPartitionDetail(new() { EventStore = store, Namespace = @namespace, Id = id }, caller);
}
