// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;

#pragma warning disable PBN3013 // This fixture is used to generate schema, not serialize payloads.

namespace Cratis.Chronicle.Contracts.OptionalScalarsLost;

[ProtoContract]
public class UnpublishedMeasurement
{
    [ProtoMember(1)]
    public int? Count { get; set; }
}
