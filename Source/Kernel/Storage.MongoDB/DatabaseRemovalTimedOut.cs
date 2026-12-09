// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The exception that is thrown when operations admitted before a database removal did not finish in time, so the database was not dropped.
/// </summary>
/// <param name="databaseName">The name of the database that was not dropped.</param>
/// <param name="timeout">How long the removal waited.</param>
public class DatabaseRemovalTimedOut(string databaseName, TimeSpan timeout)
    : Exception($"Chronicle did not drop MongoDB database '{databaseName}' because operations admitted before its removal did not finish within {timeout}. The namespace removal can be retried.");
