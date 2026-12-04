// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_DbUpdateExceptionExtensions.when_classifying_a_failed_write;

public class and_sql_server_reports_the_collided_constraint : Specification
{
    [Theory]
    [InlineData(2627, "Violation of PRIMARY KEY constraint 'PK_event-log'. Cannot insert duplicate key in object 'dbo.event-log'. The duplicate key value is (5).", true)]
    [InlineData(2627, "Violation of UNIQUE KEY constraint 'unrelated_unique'. Cannot insert duplicate key in object 'dbo.event-log'. The duplicate key value is (5).", false)]
    [InlineData(2601, "Cannot insert duplicate key row in object 'dbo.event-log' with unique index 'IX_event-log_SequenceNumber'. The duplicate key value is (5).", true)]
    [InlineData(2601, "Cannot insert duplicate key row in object 'dbo.event-log' with unique index 'unrelated_unique'. The duplicate key value is (with unique index 'IX_event-log_SequenceNumber').", false)]
    [InlineData(2601, "Localized message", null)]
    void should_classify_only_a_named_sequence_key_or_request_an_occupancy_check(int number, string message, bool? isCollision) =>
        DbUpdateExceptionExtensions.IsSqlServerSequenceNumberUniqueViolation(number, message, "event-log").ShouldEqual(isCollision);
}
