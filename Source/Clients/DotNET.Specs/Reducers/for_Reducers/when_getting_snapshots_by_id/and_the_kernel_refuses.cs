// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.ReadModelExplorer;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_getting_snapshots_by_id;

public class and_the_kernel_refuses : given.all_dependencies
{
    Exception _error;

    void Establish()
    {
        var handler = Substitute.For<IReducerHandler>();
        handler.EventSequenceId.Returns(EventSequenceId.Log);
        _handlersByModelType[typeof(object)] = handler;
        _services.ReadModelExplorer.AllSnapshotsForReadModel(Arg.Any<AllSnapshotsForReadModelRequest>())
            .Returns(new QueryResult<IEnumerable<ReadModelSnapshotResponse>> { ExceptionMessages = ["The reducer snapshots could not be read."] });
    }

    async Task Because() => _error = await Catch.Exception(() => _reducers.GetSnapshotsById<object>("key"));

    [Fact] void should_report_the_query_failure() => _error.ShouldBeOfExactType<QueryFailed>();
}
