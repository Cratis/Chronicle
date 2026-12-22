// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.ReadModelExplorer;
using Cratis.Chronicle.ReadModelExplorer;

namespace Cratis.Chronicle.Services.for_QueryExecutor;

public class when_a_snapshot_query_is_refused : Specification
{
    QueryResult<int> _result;
    Exception _failure;

    void Establish() => _failure = new TargetInvocationException(new AggregateException(
        new ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason.ContinuationStale, "private detail")));

    async Task Because() => _result = await QueryExecutor.Execute(() => Task.FromException<int>(_failure));

    [Fact] void should_return_only_the_literal_code() => _result.ExceptionMessages.ShouldEqual<string>([ReadModelSnapshotErrorCodes.ContinuationStale]);
    [Fact] void should_not_return_a_stack_trace() => _result.ExceptionStackTrace.ShouldBeEmpty();
}
