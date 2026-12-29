// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.when_releasing_reporting_blanked_paths;

public class and_the_value_cannot_be_decrypted : given.a_protected_value
{
    JsonSchemaMetadataManager _manager;
    (JsonObject Value, IReadOnlyList<string> BlankedPaths) _result;

    void Establish() => _manager = _protection.ManagerWithWrongKey();

    async Task Because() => _result = await _manager.ReleaseReportingBlankedPaths("store", "ns", _schema, Person, _stored);

    [Fact] void should_report_the_blanked_path() => _result.BlankedPaths.ShouldNotBeEmpty();
    [Fact] void should_surface_an_empty_value() => _result.Value["value"]!.GetValue<string>().ShouldEqual(string.Empty);
}
