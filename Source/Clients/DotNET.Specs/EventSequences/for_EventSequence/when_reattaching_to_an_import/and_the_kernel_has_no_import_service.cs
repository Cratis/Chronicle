// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Imports;
using Grpc.Core;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_reattaching_to_an_import;

public class and_the_kernel_has_no_import_service : given.an_event_sequence
{
    Exception _error;

    void Establish() => services.Imports.GetImport(Arg.Any<GetImportRequest>())
        .Returns(Task.FromException<QueryResult<ImportProgressResponse?>>(new RpcException(new(StatusCode.Unimplemented, string.Empty))));

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.BeginImport(ImportId.New()));

    [Fact] void should_report_that_imports_are_not_supported() => _error.ShouldBeOfExactType<ImportsNotSupported>();
}
