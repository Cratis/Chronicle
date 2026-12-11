// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_cleanup_effect_fails : given.a_removal
{
    readonly Exception _failure = new InvalidOperationException("observer removal failed");
    readonly ILogger _logger = Substitute.For<ILogger>();

    void Establish()
    {
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _execute = state => state.Stage == NamespaceRemovalStage.Cleanup ? Task.FromException(_failure) : Task.CompletedTask;
        _recovery = new(
            _storage,
            async state =>
            {
                await _execute(state);
                return NamespaceRemovalStageOutcome.Completed;
            },
            _clock,
            eventStore: _store,
            abandonedEffects: _abandonedEffects,
            logger: _logger);
    }

    Task Because() => _recovery.Tick(_name);

    [Fact] void should_require_recovery() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.RecoveryRequired);
    [Fact] void should_report_the_outcome_as_unknown() => _state.LastFailure.ShouldEqual("NamespaceRemovalOutcomeUnknown");
    [Fact] void should_warn_once_with_the_failure() => _logger.Received(1).Log(
        LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Is<Exception>(error => error == _failure), Arg.Any<Func<Arg.AnyType, Exception?, string>>());
}
