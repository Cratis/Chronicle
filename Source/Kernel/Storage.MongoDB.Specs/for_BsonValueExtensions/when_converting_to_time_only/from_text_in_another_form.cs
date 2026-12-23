// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_text_in_another_form
{
    [Theory]
    [InlineData("23:59:59.123")]
    [InlineData("23:59:59")]
    [InlineData("24:00:00.0000000")]
    [InlineData(" 23:59:59.1234567")]
    [InlineData("23:59:59.1234567 ")]
    [InlineData("")]
    public void should_not_convert(string text) => new BsonString(text).ToTargetType(typeof(TimeOnly)).ShouldBeNull();
}
