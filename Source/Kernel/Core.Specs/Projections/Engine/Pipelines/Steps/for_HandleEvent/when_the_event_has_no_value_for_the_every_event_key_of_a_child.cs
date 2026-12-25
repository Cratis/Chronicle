// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_HandleEvent;

public class when_the_event_has_no_value_for_the_every_event_key_of_a_child : given.a_handle_event_step
{
    IProjection _child;

    void Establish()
    {
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _child.Path.Returns(new ProjectionPath("Items"));
        _child.Identifier.Returns(new ProjectionId("items-child"));
        _child.HasKeyResolverFor(_event.Context.EventType).Returns(true);
        _child.GetKeyResolverFor(_event.Context.EventType).Returns((_, _, _) => Task.FromResult<KeyResolverResult>(new EveryEventKeyHasNoValue()));
        _projection.ChildProjections.Returns([_child]);
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_not_project_to_the_child() => _child.DidNotReceive().OnNext(Arg.Any<ProjectionEventContext>());
    [Fact] void should_not_warn() => _logger.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)call.GetArguments()[0]! == LogLevel.Warning).ShouldBeFalse();
}
