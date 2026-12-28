// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_getting_the_last_handled_position;

public class and_reading_the_origin_fails : given.an_overlay_over_an_origin
{
    readonly InvalidOperationException _failure = new("The origin did not answer");
    Exception _exception;

    void Establish()
    {
        var origin = Substitute.For<ISink>();
        origin.FindInPrimaryOrDefault(KeyFor("a")).Returns(Task.FromException<ExpandoObject?>(_failure));
        _overlay = new(_own, origin, _tombstones);
    }

    async Task Because() => _exception = await Catch.Exception(() => _overlay.GetLastHandledPosition(KeyFor("a")));

    [Fact] public void should_let_the_failure_through() => _exception.ShouldEqual(_failure);
}
