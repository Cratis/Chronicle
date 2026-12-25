// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Integration.for_EventSequence.given;
using context = Cratis.Chronicle.Integration.for_EventSequence.when_redacting.and_a_reducer_owns_the_read_model.context;

namespace Cratis.Chronicle.Integration.for_EventSequence.when_redacting;

/// <summary>
/// The stored document of a reducer is folded again from the events that are left.
/// </summary>
/// <param name="context">The specification context.</param>
[Collection(ChronicleCollection.Name)]
public class and_a_reducer_owns_the_read_model(context context) : Given<context>(context)
{
    /// <summary>
    /// The first amount is redacted.
    /// </summary>
    /// <param name="fixture">The Chronicle fixture.</param>
    public class context(ChronicleFixture fixture) : a_reducer_with_its_own_read_model(fixture)
    {
        async Task Because()
        {
            await this.RedactEvent(FirstSequenceNumber, "remove the first amount");
            await CaptureWhen(() => TotalOf(Source) == 2);
        }
    }

    [Fact] void should_store_the_total_of_the_events_that_are_left() => Context.TotalOf(a_reducer_with_its_own_read_model.Source).ShouldEqual(2);
    [Fact] void should_preserve_the_neighbor() => Context.TotalOf(a_reducer_with_its_own_read_model.NeighborSource).ShouldEqual(7);
}
