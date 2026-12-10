// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalAbandonedEffects;

public class when_retracking_the_same_removal_stage : Specification
{
    readonly (EventStoreName Store, EventStoreNamespaceName Namespace, Guid Operation, NamespaceRemovalStage Stage) _key =
        ("store", "tenant", Guid.NewGuid(), NamespaceRemovalStage.Drop);
    readonly TaskCompletionSource _older = new();
    readonly TaskCompletionSource _newer = new();
    readonly Exception _failure = new InvalidOperationException();
    readonly ILogger<NamespaceRemovalAbandonedEffects> _logger = Substitute.For<ILogger<NamespaceRemovalAbandonedEffects>>();
    NamespaceRemovalAbandonedEffects _tracker;
    bool _newerStillRunning;
    bool _otherOperationRunning;
    bool _otherStageRunning;

    void Establish()
    {
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _tracker = new(_logger);
        _tracker.Track(_key, _older.Task);
    }

    Task Because() => Task.Run(() =>
    {
        _tracker.Track(_key, _newer.Task);
        _tracker.Track(_key, Task.CompletedTask);
        _older.SetException(_failure);
        _newerStillRunning = _tracker.IsRunning(_key);
        _otherOperationRunning = _tracker.IsRunning((_key.Store, _key.Namespace, Guid.NewGuid(), _key.Stage));
        _otherStageRunning = _tracker.IsRunning((_key.Store, _key.Namespace, _key.Operation, NamespaceRemovalStage.DeleteListing));
        _newer.SetResult();
    });

    [Fact] void should_keep_the_newer_effect_after_the_older_one_faults() => _newerStillRunning.ShouldBeTrue();
    [Fact] void should_forget_the_completed_effect() => _tracker.IsRunning(_key).ShouldBeFalse();
    [Fact] void should_not_block_a_different_operation() => _otherOperationRunning.ShouldBeFalse();
    [Fact] void should_not_block_a_different_stage() => _otherStageRunning.ShouldBeFalse();
    [Fact] void should_warn_once_for_each_late_completion() => _logger.Received(2).Log(
        LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
    [Fact] void should_warn_with_the_provider_failure() => _logger.Received(1).Log(
        LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Is<Exception>(error => error.InnerException == _failure), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
}
