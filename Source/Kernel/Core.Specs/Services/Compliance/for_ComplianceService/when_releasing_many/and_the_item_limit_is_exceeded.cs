// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Compliance;
using Grpc.Core;

namespace Cratis.Chronicle.Services.Compliance.for_ComplianceService.when_releasing_many;

public class and_the_item_limit_is_exceeded : given.a_compliance_service
{
    Exception _failure;

    async Task Because() => _failure = await Catch.Exception(() => service.ReleaseMany(new()
    {
        EventStore = request.EventStore,
        Namespace = request.Namespace,
        Schema = request.Schema,
        Items = Enumerable.Repeat(new ReleaseManyItem { Subject = request.Subject, Payload = request.Payload }, 1001).ToArray()
    }));

    [Fact] void should_reject_the_batch() => ((RpcException)_failure).StatusCode.ShouldEqual(StatusCode.InvalidArgument);
}
