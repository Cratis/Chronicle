// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_completing;

public class and_the_kernel_refuses_it_and_the_reading : given.an_event_import
{
    const string Reason = "Staging holds fewer chunks than the import was completed with.";
    ImportResult _result;

    async Task Establish()
    {
        _service.CompleteImport(Arg.Any<CompleteImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new CommandResult<AbandonImportResponse> { Response = new() { ImportId = _importId.Value, State = Contracts.Imports.ImportState.Failed, Error = Reason } });
        _service.GetImport(Arg.Any<GetImportRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(new QueryResult<ImportProgressResponse?> { IsAuthorized = false });
        await Import.Add(Events(1));
    }

    async Task Because() => _result = await Import.Complete();

    [Fact] void should_report_the_state_the_kernel_answered_with() => _result.State.ShouldEqual(ImportState.Failed);
    [Fact] void should_say_why_the_kernel_refused_it() => _result.FailureReason.ShouldEqual(Reason);
}
