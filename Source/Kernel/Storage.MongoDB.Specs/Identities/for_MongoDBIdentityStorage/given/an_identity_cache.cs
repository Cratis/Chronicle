// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB.Identities.for_MongoDBIdentityStorage.given;

public class an_identity_cache : all_dependencies
{
    protected readonly ManualTime _time = new();
    protected IdentityStorage _store;

    void Establish() => _store = new(_database, Substitute.For<ILogger<IdentityStorage>>(), _time);

    protected sealed class ManualTime : TimeProvider
    {
        public long Seconds { get; set; }

        public override long TimestampFrequency => 1;

        public override long GetTimestamp() => Seconds;
    }
}
