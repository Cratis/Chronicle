// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.ReadModelExplorer;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_getting_snapshots_by_id;

public class and_the_kernel_refuses : given.all_dependencies
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_report_the_query_failure(bool isProjection)
    {
        _projections.HasFor<object>().Returns(isProjection);
        _reducers.HasReducerFor(typeof(object)).Returns(!isProjection);
        var handler = Substitute.For<IReducerHandler>();
        handler.EventSequenceId.Returns(EventSequenceId.Log);
        _reducers.GetHandlerForReadModelType(typeof(object)).Returns(handler);
        _services.ReadModelExplorer.AllSnapshotsForReadModel(Arg.Any<AllSnapshotsForReadModelRequest>())
            .Returns(new QueryResult<IEnumerable<ReadModelSnapshotResponse>> { ExceptionMessages = ["The snapshots could not be read."] });

        var error = await Catch.Exception(() => _readModels.GetSnapshotsById<object>("key"));

        error.ShouldBeOfExactType<QueryFailed>();
    }
}
