// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_abandoning;

public class and_reading_the_import_is_refused : given.an_event_import
{
    ImportResult _result;

    void Establish()
    {
        _service.AbandonImport(Arg.Any<AbandonImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new CommandResult<AbandonImportResponse> { Response = new() { ImportId = _importId.Value, State = Contracts.Imports.ImportState.Abandoned } });
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new QueryResult<ImportProgressResponse?> { IsAuthorized = false });
    }

    async Task Because() => _result = await Import.Abandon();

    [Fact] void should_report_the_import_as_abandoned() => _result.State.ShouldEqual(ImportState.Abandoned);
    [Fact] void should_identify_the_import() => _result.ImportId.ShouldEqual(_importId);
}
