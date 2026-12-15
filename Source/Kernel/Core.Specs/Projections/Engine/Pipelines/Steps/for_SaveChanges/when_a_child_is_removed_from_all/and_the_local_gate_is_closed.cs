// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Changes;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_child_is_removed_from_all;

public class and_the_local_gate_is_closed : given.a_changeset_removing_a_child_from_all
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(null)]
    public async Task should_only_skip_parent_discovery_when_the_notifier_says_nobody_watches(bool? hasSubscribers)
    {
        var step = new SaveChanges(_writingSink, Substitute.For<IChangesetStorage>(), true, Substitute.For<ILogger<SaveChanges>>())
        {
            AnyoneWatching = () =>
            {
                _operations.Add("ask");
                return hasSubscribers is { } answer ? Task.FromResult(answer) : Task.FromException<bool>(new InvalidOperationException());
            }
        };

        await step.Perform(_projection, _context);

        if (hasSubscribers == false)
        {
            _operations.ShouldEqual(["ask", "write"]);
            _context.AffectedParentKeys.ShouldBeEmpty();
        }
        else
        {
            _operations.ShouldEqual(["ask", "lookup", "write"]);
            _context.AffectedParentKeys.ShouldContainOnly(_firstParent, _secondParent);
        }
    }
}
