// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjects;

public class when_two_subjects_write_nested_properties : given.a_fold
{
    void Because()
    {
        Contribute("profile.name", "first-subject", pathKeys: true);
        Contribute("profile.tick", "second-subject", pathKeys: true);
    }

    [Fact] void should_record_only_the_nested_value_owned_by_the_second_subject() =>
        subjects.ShouldContainOnly(new Dictionary<string, string> { ["profile/tick"] = "second-subject" });
}
