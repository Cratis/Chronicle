// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Imports;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_reattaching_to_an_import;

public class and_the_kernel_refuses : given.an_event_sequence
{
    const string Reason = "The import could not be read.";
    Exception _error;

    void Establish() => services.Imports.GetImport(Arg.Any<GetImportRequest>())
        .Returns(new QueryResult<ImportProgressResponse?> { ExceptionMessages = [Reason] });

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.BeginImport(ImportId.New()));

    [Fact] void should_report_the_query_failure() => _error.ShouldBeOfExactType<QueryFailed>();
    [Fact] void should_preserve_the_kernel_reason() => ((QueryFailed)_error).ExceptionMessages.Single().ShouldEqual(Reason);
}
