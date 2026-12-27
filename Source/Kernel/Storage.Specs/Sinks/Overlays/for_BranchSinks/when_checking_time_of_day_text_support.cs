// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks;

public class when_checking_time_of_day_text_support : given.branch_sinks
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_forward_to_the_sinks_that_write_the_container(bool snapshot)
    {
        var definition = _orders with { TimesOfDay = TimeOfDayFormat.Text };
        _namespaceSinks.EnsureCanKeepTimesOfDayAsText(definition).Returns(Task.CompletedTask);
        var sinks = snapshot
            ? new SnapshotSinks(_namespaceSinks, "tenant-a", () => _eventStore, Substitute.For<ISnapshotBranches>())
            : SinksFor(BranchScope.ForRehearsal("tenant-a", "Staging"));

        await sinks.EnsureCanKeepTimesOfDayAsText(definition);

        await _namespaceSinks.Received(1).EnsureCanKeepTimesOfDayAsText(definition);
    }
}
