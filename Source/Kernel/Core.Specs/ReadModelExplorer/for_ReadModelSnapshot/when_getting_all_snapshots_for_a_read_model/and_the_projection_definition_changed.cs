// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_the_projection_definition_changed : given.a_projection_with_a_history
{
    Exception? _error;
    string? _token;

    async Task Establish()
    {
        _token = (await Snapshots(limit: 1)).Single().ContinuationToken;
        var definition = await _projection.GetDefinition();
        _projection.GetDefinition().Returns(definition with { InitialModelState = new JsonObject { ["changed"] = true } });
    }

    async Task Because() => _error = await Catch.Exception(() => Snapshots(limit: 1, token: _token));

    [Fact] void should_refuse_the_request() => ((ReadModelSnapshotsRefused)_error!).Reason.ShouldEqual(ReadModelSnapshotRefusalReason.ContinuationStale);
}
