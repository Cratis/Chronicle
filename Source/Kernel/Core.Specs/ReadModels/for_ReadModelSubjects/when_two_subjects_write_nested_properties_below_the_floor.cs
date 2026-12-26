// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjects;

public class when_two_subjects_write_nested_properties_below_the_floor : given.a_fold
{
    void Because()
    {
        Contribute("profile.name", "first-subject");
        Contribute("profile.tick", "second-subject");
    }

    [Fact] void should_record_only_the_last_writer_for_the_top_level_property() =>
        subjects.ShouldContainOnly(new Dictionary<string, string> { ["profile"] = "second-subject" });
}
