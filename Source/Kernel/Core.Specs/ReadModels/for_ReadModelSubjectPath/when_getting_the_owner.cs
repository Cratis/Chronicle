// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjectPath;

public class when_getting_the_owner : Specification
{
    readonly Dictionary<string, string> _subjects = new()
    {
        ["profile"] = "root",
        ["profile/home"] = "home",
        ["profile/home/street"] = "street"
    };

    [Theory]
    [InlineData("profile/home/street", "street")]
    [InlineData("profile/home/city", "home")]
    [InlineData("profile/homepage", "root")]
    [InlineData("other/home", "document")]
    void should_be_the_one_with_the_longest_matching_key(string path, string expected) =>
        ReadModelSubjectPath.OwnerOf(path, _subjects, "document").ShouldEqual(expected);
}
