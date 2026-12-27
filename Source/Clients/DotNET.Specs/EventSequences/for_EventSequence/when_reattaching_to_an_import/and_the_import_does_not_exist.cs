// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Imports;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_reattaching_to_an_import;

public class and_the_import_does_not_exist : given.an_event_sequence
{
    readonly ImportId _importId = ImportId.New();
    Exception _error;

    void Establish() => services.Imports.GetImport(Arg.Any<GetImportRequest>())
        .Returns(new QueryResult<ImportProgressResponse?>());

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.BeginImport(_importId));

    [Fact] void should_report_that_the_import_could_not_begin() => _error.ShouldBeOfExactType<ImportCouldNotBegin>();
    [Fact] void should_say_that_the_import_does_not_exist() => _error.Message.ShouldEqual($"Import '{_importId}' does not exist.");
}
