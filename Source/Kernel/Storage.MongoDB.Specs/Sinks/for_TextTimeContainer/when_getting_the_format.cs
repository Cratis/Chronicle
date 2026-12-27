// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeContainer;

public class when_getting_the_format : Specification
{
    [Fact] void should_be_text_with_the_validator() => TextTimeContainer.FormatOf(ListedWith(TextTimeContainer.Validator)).ShouldEqual(TimeOfDayFormat.Text);
    [Fact] void should_be_date_with_another_validator() => TextTimeContainer.FormatOf(ListedWith(new BsonDocument("name", "required"))).ShouldEqual(TimeOfDayFormat.Date);
    [Fact] void should_be_date_without_a_validator() => TextTimeContainer.FormatOf(new BsonDocument("options", new BsonDocument())).ShouldEqual(TimeOfDayFormat.Date);
    [Fact] void should_be_date_for_a_missing_container() => TextTimeContainer.FormatOf(null).ShouldEqual(TimeOfDayFormat.Date);

    static BsonDocument ListedWith(BsonDocument validator) => new("options", new BsonDocument("validator", validator));
}
