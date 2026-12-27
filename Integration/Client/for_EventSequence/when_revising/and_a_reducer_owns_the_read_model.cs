// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Integration.for_EventSequence.given;
using context = Cratis.Chronicle.Integration.for_EventSequence.when_revising.and_a_reducer_owns_the_read_model.context;

namespace Cratis.Chronicle.Integration.for_EventSequence.when_revising;

/// <summary>
/// The stored document of a reducer is folded again from the revised events.
/// </summary>
/// <param name="context">The specification context.</param>
[Collection(ChronicleCollection.Name)]
public class and_a_reducer_owns_the_read_model(context context) : Given<context>(context)
{
    /// <summary>
    /// The second amount is revised from 2 to 7.
    /// </summary>
    /// <param name="fixture">The Chronicle fixture.</param>
    public class context(ChronicleFixture fixture) : a_reducer_with_its_own_read_model(fixture)
    {
        async Task Because()
        {
            await this.ReviseEvent(SecondSequenceNumber, new ContentContributionRecorded(Source, 7));
            await CaptureWhen(() => TotalOf(Source) == 10);
        }
    }

    [Fact] void should_store_the_total_of_the_revised_events() => Context.TotalOf(a_reducer_with_its_own_read_model.Source).ShouldEqual(10);
    [Fact] void should_preserve_the_neighbor() => Context.TotalOf(a_reducer_with_its_own_read_model.NeighborSource).ShouldEqual(7);
}
