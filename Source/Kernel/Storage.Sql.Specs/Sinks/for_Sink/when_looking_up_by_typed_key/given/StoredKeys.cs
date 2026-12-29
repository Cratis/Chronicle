// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

/// <summary>
/// The key of <see cref="TypedKeys.For(string)"/> as earlier versions stored it, written as a SQL literal.
/// </summary>
public static class StoredKeys
{
    public static string Literal(string keyType, bool isPostgreSql) => keyType switch
    {
        "time" => "'23:59:00'",

        // Npgsql cuts the seventh digit, where the server rounds it in a literal.
        "time-fraction" => isPostgreSql ? "'23:59:30.123456'" : "'23:59:30.1234567'",
        "date-time-utc" or "date-time-unspecified" => "'2024-03-01 13:14:15.123456'",
        "date-time-offset" => "'2024-03-01 13:14:15.123456+00:00'",
        "date" => "'2024-03-01'",
        "int32" => "42",
        "int64" or "uint64" => "5000000000",
        "double" => "1.0",
        "decimal" => "'2'",
        "boolean" => isPostgreSql ? "TRUE" : "1",
        "guid" => "'0f8fad5b-d9cb-469f-a165-70867728950e'",
        _ => throw new ArgumentOutOfRangeException(nameof(keyType), keyType, "Unknown key type")
    };
}
