// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf.Grpc.Configuration;

#pragma warning disable SA1649 // File name should match first type name

namespace Cratis.Chronicle.Contracts.OptionalScalarsConflict;

[Service]
public interface IMeasurements
{
    [Operation]
    Task<Responses.Measurement> Read(Requests.Measurement request);
}
