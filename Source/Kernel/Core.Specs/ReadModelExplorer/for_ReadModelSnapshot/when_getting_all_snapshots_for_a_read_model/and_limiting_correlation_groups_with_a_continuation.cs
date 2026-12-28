// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_limiting_correlation_groups_with_a_continuation : given.a_projection_with_a_history
{
    ReadModelSnapshot _firstPage;
    IEnumerable<ReadModelSnapshot> _secondPage;

    async Task Establish() => _firstPage = (await Snapshots(limit: 1)).Single();

    async Task Because() => _secondPage = await Snapshots(limit: 1, token: _firstPage.ContinuationToken);

    [Fact] void should_page_by_whole_correlation_groups() =>
        _secondPage.Prepend(_firstPage).Select(snapshot => snapshot.CorrelationId).ShouldEqual<Guid>([FirstCorrelation.Value, SecondCorrelation.Value]);

    [Fact] void should_end_after_the_second_correlation() => _secondPage.Single().ContinuationToken.ShouldBeNull();
}
