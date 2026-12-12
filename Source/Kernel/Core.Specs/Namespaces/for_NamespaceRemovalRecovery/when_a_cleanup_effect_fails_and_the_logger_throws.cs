// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_cleanup_effect_fails_and_the_logger_throws : given.a_failing_cleanup_effect
{
    Exception? _error;

    void Establish() => _logger
        .When(logger => logger.Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
        .Do(_ => throw new InvalidOperationException("logger failed"));

    async Task Because() => _error = await Catch.Exception(() => _recovery.Tick(_name));

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_still_require_recovery() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.RecoveryRequired);
    [Fact] void should_still_report_the_outcome_as_unknown() => _state.LastFailure.ShouldEqual("NamespaceRemovalOutcomeUnknown");
}
