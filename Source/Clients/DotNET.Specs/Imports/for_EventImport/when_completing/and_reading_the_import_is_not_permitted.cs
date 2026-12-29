// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_completing;

public class and_reading_the_import_is_not_permitted : given.an_event_import
{
    Exception _error;

    async Task Establish()
    {
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new QueryResult<ImportProgressResponse?> { IsAuthorized = false });
        await Import.Add(Events(1));
    }

    async Task Because()
    {
        // Bounds the wait when the refusal is not recognized; it is not reached otherwise.
        using var giveUp = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        _error = await Catch.Exception(() => Import.Complete(giveUp.Token));
    }

    [Fact] void should_stop_with_a_query_failure() => _error.ShouldBeOfExactType<QueryFailed>();
    [Fact] void should_say_why() => _error.Message.ShouldEqual("Query failed: Unauthorized");
}
