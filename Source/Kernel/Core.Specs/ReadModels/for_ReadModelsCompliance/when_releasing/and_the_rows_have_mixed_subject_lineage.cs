// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_releasing;

public class and_the_rows_have_mixed_subject_lineage : given.all_dependencies
{
    IEnumerable<(ExpandoObject Instance, bool Released)> _result;
    ExpandoObject _withDefaultSubject;
    ExpandoObject _withPropertySubject;
    ExpandoObject _withUnrelatedPropertySubject;

    void Establish()
    {
        _withDefaultSubject = new();
        ((IDictionary<string, object?>)_withDefaultSubject)[WellKnownProperties.Subject] = Identifier;

        _withPropertySubject = new();
        ((IDictionary<string, object?>)_withPropertySubject)[WellKnownProperties.Subjects] =
            ReadModelSubjects.ToExpandoObject(new Dictionary<string, string> { ["name"] = Identifier });

        _withUnrelatedPropertySubject = new();
        ((IDictionary<string, object?>)_withUnrelatedPropertySubject)[WellKnownProperties.Subjects] =
            ReadModelSubjects.ToExpandoObject(new Dictionary<string, string> { ["other"] = Identifier });
    }

    async Task Because() => _result = await _compliance.ReleaseWithStatus(
        EventStore,
        EventStoreNamespace,
        _schemaWithPii,
        [_instance, _withDefaultSubject, _withUnrelatedPropertySubject, _withPropertySubject]);

    [Fact] void should_mark_only_the_rows_for_which_release_ran() =>
        _result.Select(row => row.Released).ToArray().ShouldEqual(new[] { false, true, false, true });
}
