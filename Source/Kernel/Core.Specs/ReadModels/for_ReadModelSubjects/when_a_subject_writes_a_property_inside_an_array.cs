// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjects;

public class when_a_subject_writes_a_property_inside_an_array : given.a_fold
{
    void Because() => Contribute("profile.[contacts].email", "array-subject", pathKeys: true);

    [Fact] void should_record_the_owner_at_the_array_path() =>
        subjects.ShouldContainOnly(new Dictionary<string, string> { ["profile/contacts"] = "array-subject" });
}
