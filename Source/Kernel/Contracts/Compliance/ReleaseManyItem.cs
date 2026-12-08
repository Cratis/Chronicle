// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Compliance;

/// <summary>
/// Represents one payload to release in a <see cref="ReleaseManyRequest"/>.
/// </summary>
[ProtoContract]
public class ReleaseManyItem
{
    /// <summary>
    /// Gets or sets the subject used as the encryption key identifier.
    /// </summary>
    [ProtoMember(1)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the JSON payload to decrypt.
    /// </summary>
    [ProtoMember(2)]
    public string Payload { get; set; } = string.Empty;
}
