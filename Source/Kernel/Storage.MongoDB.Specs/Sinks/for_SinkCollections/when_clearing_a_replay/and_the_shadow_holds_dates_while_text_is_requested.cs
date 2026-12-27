// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_clearing_a_replay;

public class and_the_shadow_holds_dates_while_text_is_requested : given.sink_collections_over_a_substituted_database
{
    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish()
    {
        Holds(Shadow, TimeOfDayFormat.Date);
        _collections.ResumeValidatedReplay();
    }

    Task Because() => _collections.ClearValidatedReplay();

    [Fact] void should_drop_it() => _database.Received(1).DropCollectionAsync(Shadow, Arg.Any<CancellationToken>());
    [Fact] void should_create_it_again_holding_text() => FormatIn(Shadow).ShouldEqual(TimeOfDayFormat.Text);
}
