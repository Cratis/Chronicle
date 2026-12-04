// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_DbUpdateExceptionExtensions.when_classifying_a_failed_write;

public class and_postgres_reports_the_collided_constraint : Specification
{
    [Theory]
    [InlineData("PK_event-log", "event-log", true)]
    [InlineData("unrelated_unique", "event-log", false)]
    [InlineData("PK_event-log", "cratis_named_tags", false)]
    void should_classify_only_the_event_sequence_primary_key(string constraint, string table, bool isCollision)
    {
        var exception = new DbUpdateException("The write failed.", new PostgresException("duplicate key value", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, tableName: table, constraintName: constraint));
        exception.IsSequenceNumberUniqueViolation("event-log").ShouldEqual((bool?)isCollision);
    }
}
