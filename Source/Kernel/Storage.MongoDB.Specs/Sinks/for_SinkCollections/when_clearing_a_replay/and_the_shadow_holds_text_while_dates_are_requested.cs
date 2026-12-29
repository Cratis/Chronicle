// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_clearing_a_replay;

public class and_the_shadow_holds_text_while_dates_are_requested : given.sink_collections_over_a_substituted_database
{
    void Establish()
    {
        Holds(Shadow, TimeOfDayFormat.Text);
        _collections.ResumeValidatedReplay();
    }

    Task Because() => _collections.ClearValidatedReplay();

    [Fact] void should_drop_it() => _database.Received(1).DropCollectionAsync(Shadow, Arg.Any<CancellationToken>());
    [Fact] void should_leave_it_missing() => FormatIn(Shadow).ShouldBeNull();
}
