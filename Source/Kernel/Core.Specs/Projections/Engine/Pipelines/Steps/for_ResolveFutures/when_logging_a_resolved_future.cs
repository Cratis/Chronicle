// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_logging_a_resolved_future : given.a_resolve_futures_step_over_a_real_grain
{
    const string Parent = "fictional-private-parent-key";

    async Task Establish()
    {
        var key = new Key(Parent, ArrayIndexers.NoIndexers);
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _context = _context with { Key = key };
        ResolveWithoutChanges();
        await _grain.AddFuture(FutureAt(1) with { ParentKey = key });
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] async Task should_have_resolved_the_future() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();

    [Fact] void should_not_log_the_parent_key()
    {
        var entries = _logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log)).ToArray();
        entries.ShouldNotBeEmpty();
        entries.Any(call => call.GetArguments()[2]!.ToString()!.Contains(Parent, StringComparison.Ordinal)).ShouldBeFalse();
    }
}
