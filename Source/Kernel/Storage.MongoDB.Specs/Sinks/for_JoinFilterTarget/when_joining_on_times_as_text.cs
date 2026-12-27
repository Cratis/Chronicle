// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_JoinFilterTarget;

public class when_joining_on_times_as_text : for_MongoDBConverter.given.a_mongodb_converter_writing_times_as_text
{
    JoinFilterTarget _earlierTarget;
    JoinFilterTarget _laterTarget;
    BsonValue _notConvertible;

    void Because()
    {
        var failing = Substitute.For<IMongoDBConverter>();
        failing.TimeOfDayFormat.Returns(TimeOfDayFormat.Text);
        failing.ToBsonValue(Arg.Any<object?>(), Arg.Any<PropertyPath>()).Returns(_ => throw new FormatException());

        _earlierTarget = JoinFilterTarget.ForRoot(_converter, "time", _earlier, () => { });
        _laterTarget = JoinFilterTarget.ForRoot(_converter, "time", _later, () => { });
        _notConvertible = JoinFilterTarget.ComparandFor(failing, _earlier, "time", () => { });
    }

    [Fact] void should_compare_with_the_stored_text_of_the_earlier_time() => _earlierTarget.Value.ShouldEqual(new BsonString(Earlier));
    [Fact] void should_tell_a_time_below_a_millisecond_apart() => _laterTarget.Value.ShouldEqual(new BsonString(Later));
    [Fact] void should_compare_with_the_text_when_the_value_is_not_convertible() => _notConvertible.ShouldEqual(new BsonString(Earlier));
}
