// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents the request for the job that validates and commits an import.
/// </summary>
/// <param name="ImportId">The import to commit; the event store and namespace are the job's own.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Imports.ImportEventsRequest")]
public record ImportEventsRequest([Id(0)] ImportId ImportId) : IJobRequest
{
    /// <summary>Gets the kernel-proven caller of the closing command, if recorded.</summary>
    [Id(1)]
    public PrincipalKey? Caller { get; init; }

    /// <summary>Gets the basis on which the kernel admitted the closing command, if recorded.</summary>
    [Id(2)]
    public ImportAdmission? Admission { get; init; }
}
