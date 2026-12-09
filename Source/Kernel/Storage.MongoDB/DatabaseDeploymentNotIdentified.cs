// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The exception that is thrown when a database cannot be removed because it is also open through another connection
/// whose deployment cannot be told apart from the one being removed.
/// </summary>
/// <param name="databaseName">The name of the database that was not dropped.</param>
public class DatabaseDeploymentNotIdentified(string databaseName)
    : Exception($"Chronicle did not drop MongoDB database '{databaseName}' because a database of that name is also open through another connection, and Chronicle cannot tell whether it is the same deployment. The namespace removal can be retried once that connection has identified its deployment.");
