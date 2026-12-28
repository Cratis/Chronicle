// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_completing;

public class and_reading_the_import_is_temporarily_refused : given.an_event_import
{
    ImportResult _result;

    async Task Establish()
    {
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>()).Returns(
            new QueryResult<ImportProgressResponse?> { ExceptionMessages = ["The storage is not available."] },
            new QueryResult<ImportProgressResponse?> { Data = new() { ImportId = _importId.Value, State = Contracts.Imports.ImportState.Completed, EventsCommitted = 1 } });
        await Import.Add(Events(1));
    }

    async Task Because() => _result = await Import.Complete();

    [Fact] void should_keep_waiting_until_the_import_completed() => _result.State.ShouldEqual(ImportState.Completed);
    [Fact] void should_report_the_committed_events() => _result.EventsCommitted.ShouldEqual(1L);
}
