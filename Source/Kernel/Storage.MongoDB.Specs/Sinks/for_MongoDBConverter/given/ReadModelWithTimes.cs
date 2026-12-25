// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.given;

public record ReadModelWithTimes(TimeOnly Id, TimeOnly Time, IEnumerable<TimeOnly> Times, IEnumerable<ChildWithTimeIdentifier> Children);
