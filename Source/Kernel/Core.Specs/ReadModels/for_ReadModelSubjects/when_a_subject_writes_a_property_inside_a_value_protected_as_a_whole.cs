// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSubjects;

public class when_a_subject_writes_a_property_inside_a_value_protected_as_a_whole : given.a_fold
{
    void Because() => Contribute("person.manager.name", "second-subject", pathKeys: true);

    [Fact] void should_record_the_owner_of_the_protected_value() =>
        subjects.ShouldContainOnly(new Dictionary<string, string> { ["person/manager"] = "second-subject" });
}
