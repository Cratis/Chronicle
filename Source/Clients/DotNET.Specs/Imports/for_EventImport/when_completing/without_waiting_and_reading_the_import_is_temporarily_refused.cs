// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_completing;

public class without_waiting_and_reading_the_import_is_temporarily_refused : given.an_event_import
{
    ImportResult _result;

    void Establish()
    {
        _options = ImportOptions.Default with { WaitForCommit = false };
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new QueryResult<ImportProgressResponse?> { ExceptionMessages = ["The storage is not available."] });
    }

    async Task Because()
    {
        await Import.Add(Events(1));
        _result = await Import.Complete();
    }

    [Fact] void should_report_the_state_the_kernel_answered_the_completion_with() => _result.State.ShouldEqual(ImportState.Validating);
    [Fact] void should_identify_the_import() => _result.ImportId.ShouldEqual(_importId);
}
