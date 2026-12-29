// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_unsubscribing_an_observer_fails : given.a_namespace_remover
{
    const string SensitiveDetail = "sensitive provider detail";
    readonly InvalidOperationException _failure = new(SensitiveDetail);
    readonly List<(Dictionary<string, string> Values, Exception? Exception)> _warnings = [];
    Exception? _error;

    void Establish()
    {
        var logger = Substitute.For<ILogger<NamespaceRemover>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        logger.When(log => log.Log(LogLevel.Warning, Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
            .Do(call => _warnings.Add((
                ((IEnumerable<KeyValuePair<string, object?>>)call[2]).ToDictionary(pair => pair.Key, pair => $"{pair.Value}"),
                (Exception?)call[3])));
        _remover = new NamespaceRemover(_grainFactory, _storage, _reminderTable, logger, _namespaceCasing, _grainDeactivation, _cacheRelease, _incarnations);
        _observer.Unsubscribe().Returns(Task.FromException(_failure));
    }

    async Task Because() => _error = await Catch.Exception(() => _remover.Execute(_eventStore, _namespace, NamespaceRemovalStage.Cleanup));

    [Fact] void should_propagate_the_original_failure() => ReferenceEquals(_error, _failure).ShouldBeTrue();
    [Fact] void should_warn_once() => _warnings.Count.ShouldEqual(1);
    [Fact] void should_identify_the_observer() => _warnings[0].Values["ObserverKey"].ShouldEqual(new ObserverKey(_observerId, _eventStore, _namespace, EventSequenceId.Log).ToString());
    [Fact] void should_identify_the_step() => _warnings[0].Values["Step"].ShouldEqual(nameof(IObserver.Unsubscribe));
    [Fact] void should_identify_the_exception_type() => _warnings[0].Values["ExceptionType"].ShouldEqual(typeof(InvalidOperationException).FullName);
    [Fact] void should_not_include_sensitive_details() => _warnings[0].Values.Values.Any(value => value.Contains(SensitiveDetail, StringComparison.Ordinal)).ShouldBeFalse();
    [Fact] void should_not_attach_the_exception() => _warnings[0].Exception.ShouldBeNull();
}
