// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_completing;

public class and_the_import_no_longer_exists : given.an_event_import
{
    ImportResult? _result;

    async Task Establish()
    {
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new QueryResult<ImportProgressResponse?>());
        await Import.Add(Events(1));
    }

    async Task Because()
    {
        // Bounds the wait when the missing import is not recognized; it is not reached otherwise.
        using var giveUp = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await Catch.Exception(async () => _result = await Import.Complete(giveUp.Token));
    }

    [Fact] void should_report_the_import_as_failed() => (_result?.State).ShouldEqual(ImportState.Failed);
    [Fact] void should_say_that_the_import_does_not_exist() => (_result?.FailureReason).ShouldEqual($"Import '{_importId}' does not exist.");
}
