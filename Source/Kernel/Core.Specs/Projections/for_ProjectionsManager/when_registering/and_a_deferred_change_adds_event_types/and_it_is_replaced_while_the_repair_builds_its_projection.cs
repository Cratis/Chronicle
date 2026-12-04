// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The repair of a deferred change is building its projection when the definition is replaced again, by a
/// registration that is deferred too. The replaced definition must not subscribe the observer, nor settle what the
/// one that replaced it owes.
/// </summary>
public class and_it_is_replaced_while_the_repair_builds_its_projection : given.a_deferred_change_replaced_by_another_deferred_change
{
    readonly TaskCompletionSource<Engine.IProjection> _replacedProjection = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _buildingReplaced = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<EventTypeSet> _subscribedWith = [];

    protected override Task<Engine.IProjection> BuildTheReplacedProjection()
    {
        _buildingReplaced.TrySetResult();
        return _replacedProjection.Task;
    }

    async Task Because()
    {
        await _grain.Register([_incoming]);
        var repair = _silo.TimerRegistry.FireAllAsync();
        await _buildingReplaced.Task;

        await RegisterTheLatestDeferred();
        _subscribedWith.Add(_subscribedEventTypes);

        _replacedProjection.SetResult(_engineProjection);
        await repair;
        _subscribedWith.Add(_subscribedEventTypes);

        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_subscribe_while_the_latest_definition_is_deferred() => _subscribedWith[0].Ids.ShouldContainOnly(_previousEventTypes.Select(_ => _.Id));
    [Fact] void should_never_subscribe_with_the_event_types_of_the_replaced_definition() => _subscribedWith.Exists(_ => _.Ids.SetEquals(_currentEventTypes.Select(_ => _.Id))).ShouldBeFalse();
    [Fact] void should_end_subscribed_with_the_event_types_of_the_latest_definition() => _subscribedEventTypes.Ids.ShouldContainOnly(_latestEventTypes.Select(_ => _.Id));
    [Fact] void should_subscribe_only_once() => _subscribes.ShouldEqual(1);
    [Fact] void should_record_the_latest_definition() => _state.Projections.ShouldContainOnly(_latest);
}
