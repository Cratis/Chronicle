// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.given;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Services.Observation.for_FailedPartitionSummaries;

public class when_a_caller_cannot_read_the_partition : for_QueryExecutor.given.a_routed_query
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_refuse_a_caller_with_only_append_access_without_reading_storage(bool grpc)
    {
        using var caller = new an_entitled_caller(access: StoreAccess.Append);
        var storage = Substitute.For<IStorage>();
        var id = Guid.NewGuid();

        var authorized = grpc
            ? (await given.FailedPartitionDetailCalls.Grpc(storage, "store", "namespace", id, caller.Context)).IsAuthorized
            : (await given.FailedPartitionDetailCalls.Arc(storage, "store", "namespace", id, caller.Http.RequestServices)).IsAuthorized;

        authorized.ShouldBeFalse();
        storage.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_refuse_a_non_administrator_addressing_the_system_store_without_reading_storage(bool grpc)
    {
        _caller = CallerNamed(OrdinaryUser);
        await using var caller = (ServiceProvider)CreateServices();
        var storage = Substitute.For<IStorage>();
        var id = Guid.NewGuid();

        var authorized = grpc
            ? (await given.FailedPartitionDetailCalls.Grpc(storage, "sYsTeM", "namespace", id, CallFor(new(), _caller))).IsAuthorized
            : (await given.FailedPartitionDetailCalls.Arc(storage, "sYsTeM", "namespace", id, caller)).IsAuthorized;

        authorized.ShouldBeFalse();
        storage.ReceivedCalls().ShouldBeEmpty();
    }
}
