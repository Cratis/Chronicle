// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_a_traced_delivery_fails : given.a_traced_observer_with_a_page_subscriber
{
    void Establish() =>
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(Task.FromException<ObserverPageResult>(new InvalidOperationException("Broken page")));

    Task Because() => HandlePageForTwoPartitions();

    [Fact] void should_mark_the_page_delivery_as_failed() => Pages.Single().Status.ShouldEqual(ActivityStatusCode.Error);
    [Fact] void should_record_only_the_type_of_the_failure() => Pages.Single().GetTagItem("error.type").ShouldEqual(typeof(InvalidOperationException).FullName);
}
