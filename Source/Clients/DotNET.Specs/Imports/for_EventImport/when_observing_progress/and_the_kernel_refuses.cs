// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;
using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Imports;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Imports.for_EventImport.when_observing_progress;

public class and_the_kernel_refuses : given.an_event_import
{
    readonly List<ImportProgress> _progress = [];
    Exception? _error;

    void Establish() => _service.ObserveImport(Arg.Any<ObserveImportRequest>()).Returns(Observable.Return(
        new QueryResult<ImportProgressResponse> { ExceptionMessages = ["The import progress could not be read."] },
        ImmediateScheduler.Instance));

    void Because()
    {
        using var subscription = Import.Progress.Subscribe(_progress.Add, error => _error = error);
    }

    [Fact] void should_end_with_a_query_failure() => _error.ShouldBeOfExactType<QueryFailed>();
    [Fact] void should_not_report_progress() => _progress.ShouldBeEmpty();
}
