// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_a_namespace_keeps_failing : given.a_startup_task_with_metrics
{
    void Establish()
    {
        EventStoreNamespaceName failing = "failing";
        var failingStorage = Substitute.For<IEventStoreNamespaceStorage>();
        failingStorage.HasPersistedState().Returns(Task.FromException<bool>(new IOException()));
        _eventStoreStorage.GetNamespace(failing).Returns(failingStorage);
        _namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([_namespace, failing]));
    }

    Task Because() => Execute();

    [Theory]
    [InlineData("completed")]
    [InlineData("failed")]
    void should_report_each_namespace_once(string outcome) =>
        Collect().Single(_ => _.Instrument == WellKnownMetricNames.StartupBackgroundUnits &&
            _.IsTagged(WellKnownTelemetryAttributes.StartupBackgroundOutcome, outcome))
            .Value.ShouldEqual(1d);
}
