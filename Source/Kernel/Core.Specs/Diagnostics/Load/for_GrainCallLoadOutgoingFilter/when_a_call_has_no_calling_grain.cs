// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_GrainCallLoadOutgoingFilter;

public class when_a_call_has_no_calling_grain : Specification
{
    string _caller;

    async Task Because()
    {
        using var meter = new Meter(nameof(when_a_call_has_no_calling_grain));
        var load = new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, meter, new ManualTimeProvider());
        var context = Substitute.For<IOutgoingGrainCallContext>();
        context.InterfaceMethod.Returns(typeof(IObserver).GetMethod(nameof(IObserver.GetSubscription)));
        context.TargetId.Returns(GrainId.Create("observer", "id#the-store"));
        context.SourceId.Returns((GrainId?)null);
        var answer = new TaskCompletionSource();
        context.Invoke().Returns(answer.Task);

        var call = new GrainCallLoadOutgoingFilter(load).Invoke(context);
        _caller = PendingOperationScrape.Read(meter).Single().Caller;
        answer.SetResult();
        await call;
    }

    [Fact] void should_record_the_caller_as_service() => _caller.ShouldEqual("service");
}
