// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_text_in_another_form : Specification
{
    static readonly string[] _texts =
    [
        "23:59:59.123",
        "23:59:59",
        "24:00:00.0000000",
        " 23:59:59.1234567",
        "23:59:59.1234567 ",
        string.Empty
    ];

    IEnumerable<string> _converted;

    void Because() => _converted = _texts.Where(text => new BsonString(text).ToTargetType(typeof(TimeOnly)) is not null).ToArray();

    [Fact] void should_not_convert_any_of_them() => _converted.ShouldBeEmpty();
}
