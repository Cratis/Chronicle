// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Integration.for_EventSequence.given;
using context = Cratis.Chronicle.Integration.for_EventSequence.when_redacting.and_the_only_event_of_a_reduced_document_is_removed.context;

namespace Cratis.Chronicle.Integration.for_EventSequence.when_redacting;

/// <summary>
/// The stored document of a reducer is removed when none of its events are left.
/// </summary>
/// <param name="context">The specification context.</param>
[Collection(ChronicleCollection.Name)]
public class and_the_only_event_of_a_reduced_document_is_removed(context context) : Given<context>(context)
{
    /// <summary>
    /// The only amount of the neighbor is redacted.
    /// </summary>
    /// <param name="fixture">The Chronicle fixture.</param>
    public class context(ChronicleFixture fixture) : a_reducer_with_its_own_read_model(fixture)
    {
        async Task Because()
        {
            await this.RedactEvent(NeighborSequenceNumber, "remove the only amount");
            await CaptureWhen(() => TotalOf(NeighborSource) is null);
        }
    }

    [Fact] void should_remove_the_document() => Context.TotalOf(a_reducer_with_its_own_read_model.NeighborSource).ShouldBeNull();
    [Fact] void should_preserve_the_other_document() => Context.TotalOf(a_reducer_with_its_own_read_model.Source).ShouldEqual(5);
}
