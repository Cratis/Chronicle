// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;
using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_observing_progress;

public class and_a_result_has_no_data : given.an_event_import
{
    readonly List<ImportId> _reportedImports = [];
    Exception? _error;

    void Establish() => _service.ObserveImport(Arg.Any<ObserveImportRequest>()).Returns(
        new QueryResult<ImportProgressResponse>[] { new(), new() { Data = new() { ImportId = _importId.Value } } }
            .ToObservable(ImmediateScheduler.Instance));

    void Because()
    {
        using var subscription = Import.Progress.Subscribe(progress => _reportedImports.Add(progress.ImportId), error => _error = error);
    }

    [Fact] void should_only_report_the_present_progress() => _reportedImports.Single().ShouldEqual(_importId);
    [Fact] void should_not_end_with_an_error() => _error.ShouldBeNull();
}
