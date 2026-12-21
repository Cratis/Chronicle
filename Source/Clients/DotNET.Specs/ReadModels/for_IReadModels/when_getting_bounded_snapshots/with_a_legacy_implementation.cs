// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_IReadModels.when_getting_bounded_snapshots;

public class with_a_legacy_implementation : Specification
{
    IReadModels _readModels;
    Exception _error;

    void Establish() => _readModels = new given.LegacyReadModels(Substitute.For<IReadModels>());

    async Task Because() => _error = await Catch.Exception(() => _readModels.GetSnapshotsById<object>("key", new(Limit: 1)));

    [Fact] void should_report_that_bounded_snapshots_are_unavailable() => _error.ShouldBeOfExactType<ReadModelSnapshotsCannotBeBounded>();
}
