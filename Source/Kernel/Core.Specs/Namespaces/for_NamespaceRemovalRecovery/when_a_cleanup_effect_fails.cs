// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_cleanup_effect_fails : given.a_failing_cleanup_effect
{
    /// <summary>Generated log state is pooled and cleared after the call, so each warning is captured while it is logged.</summary>
    readonly List<(Dictionary<string, string> Values, Exception? Exception)> _warnings = [];

    void Establish() => _logger
        .When(logger => logger.Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
        .Do(call => _warnings.Add((
            ((IEnumerable<KeyValuePair<string, object?>>)call[2]).ToDictionary(pair => pair.Key, pair => $"{pair.Value}"),
            (Exception?)call[3])));

    Task Because() => _recovery.Tick(_name);

    [Fact] void should_require_recovery() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.RecoveryRequired);
    [Fact] void should_report_the_outcome_as_unknown() => _state.LastFailure.ShouldEqual("NamespaceRemovalOutcomeUnknown");
    [Fact] void should_warn_once() => _warnings.Count.ShouldEqual(1);
    [Fact] void should_name_the_exception_types() => _warnings[0].Values["ExceptionTypes"].ShouldEqual($"{typeof(InvalidOperationException).FullName} <- {typeof(TimeoutException).FullName}");
    [Fact] void should_not_include_any_exception_message() => _warnings[0].Values.Values.Any(value => value.Contains(SensitiveDetail)).ShouldBeFalse();
    [Fact] void should_not_attach_the_exception() => _warnings[0].Exception.ShouldBeNull();
}
