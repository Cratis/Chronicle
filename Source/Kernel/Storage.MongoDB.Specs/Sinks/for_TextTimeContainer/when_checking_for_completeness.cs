// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeContainer;

public class when_checking_for_completeness : Specification
{
    static readonly BsonDocument[] _marked = [new("name", TextTimeContainer.IndexName)];
    static readonly BsonDocument[] _unmarked = [new("name", TextTimeContainer.DeclaredIndexName("chronicle_ix_a"))];

    [Fact] void should_accept_a_text_container_with_the_index() => Check(TimeOfDayFormat.Text, _marked).ShouldBeNull();
    [Fact] void should_accept_a_date_container_without_the_index() => Check(TimeOfDayFormat.Date, _unmarked).ShouldBeNull();
    [Fact] void should_refuse_the_validator_without_the_index() => Check(TimeOfDayFormat.Text, _unmarked).ShouldBeOfExactType<IncompleteTextTimeContainer>();
    [Fact] void should_refuse_the_index_without_the_validator() => Check(TimeOfDayFormat.Date, _marked).ShouldBeOfExactType<IncompleteTextTimeContainer>();

    static Exception Check(TimeOfDayFormat format, BsonDocument[] indexes) =>
        Catch.Exception(() => TextTimeContainer.ThrowIfIncomplete("things", format, indexes))!;
}
