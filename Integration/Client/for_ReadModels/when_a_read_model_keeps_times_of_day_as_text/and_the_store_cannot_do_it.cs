// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402

using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Grpc.Core;
using context = Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text.and_the_store_cannot_do_it.context;

namespace Cratis.Chronicle.Integration.for_ReadModels.when_a_read_model_keeps_times_of_day_as_text;

/// <summary>
/// The refusal is made in the kernel, so this proves that its reason reaches the application.
/// </summary>
/// <param name="context">The test context.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_store_cannot_do_it(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : Specification(fixture)
    {
        public Exception? Error { get; private set; }

        public bool StoreKeepsText => StoredReadModelDocument.CanBeInspected(ChronicleFixture);

        public override IEnumerable<Type> EventTypes => [typeof(ShiftPlanned)];

        async Task Because() => Error = await Catch.Exception(EventStore.ReadModels.Register<ExplicitlyKeptShift>);
    }

    [Fact] void should_only_refuse_when_the_store_cannot_keep_text() => (Context.Error is null).ShouldEqual(Context.StoreKeepsText);
    [Fact] void should_refuse_with_a_failed_precondition() => (Context.StoreKeepsText || Context.Error is RpcException { StatusCode: StatusCode.FailedPrecondition }).ShouldBeTrue();
    [Fact] void should_say_what_to_do() => (Context.StoreKeepsText || Context.Error?.Message.Contains("Remove [TimesOfDayAsText], or store the read model in a sink that supports it.") == true).ShouldBeTrue();
}

[TimesOfDayAsText]
[FromEvent<ShiftPlanned>]
public record ExplicitlyKeptShift(string Id, TimeOnly Start);
