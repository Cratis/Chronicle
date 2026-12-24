// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Arc.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_ReplayTableNames;

public class when_naming_a_replay_table : Specification
{
    static readonly string _fitting = new('x', 56);
    static readonly string _tooLong = new('x', 57);
    static readonly string _multiByte = new('\u00e6', 40);
    string _fittingName;
    string _tooLongName;
    string _firstName;
    string _secondName;
    string _multiByteName;
    string _backupName;
    string _sqlServerName;
    string _sqliteName;

    void Because()
    {
        _fittingName = ReplayTableNames.For(DatabaseType.PostgreSql, _fitting);
        _tooLongName = ReplayTableNames.For(DatabaseType.PostgreSql, _tooLong);
        _firstName = ReplayTableNames.For(DatabaseType.PostgreSql, $"{_tooLong}a");
        _secondName = ReplayTableNames.For(DatabaseType.PostgreSql, $"{_tooLong}b");
        _multiByteName = ReplayTableNames.For(DatabaseType.PostgreSql, _multiByte);
        _backupName = ReplayTableNames.ForBackup(DatabaseType.PostgreSql, $"{_tooLong}-20260607110000-11111111");
        _sqlServerName = ReplayTableNames.For(DatabaseType.SqlServer, _tooLong);
        _sqliteName = ReplayTableNames.For(DatabaseType.Sqlite, _tooLong);
    }

    [Fact] void should_keep_a_name_that_fits() => _fittingName.ShouldEqual($"replay-{_fitting}");
    [Fact] void should_keep_a_shortened_name_within_the_limit() => (Encoding.UTF8.GetByteCount(_tooLongName) <= 63).ShouldBeTrue();
    [Fact] void should_tell_names_apart_that_differ_only_at_the_end() => _firstName.ShouldNotEqual(_secondName);
    [Fact] void should_measure_a_multi_byte_name_in_bytes() => (Encoding.UTF8.GetByteCount(_multiByteName) <= 63).ShouldBeTrue();
    [Fact] void should_keep_a_backup_name_within_the_limit() => (Encoding.UTF8.GetByteCount(_backupName) <= 63).ShouldBeTrue();
    [Fact] void should_keep_the_name_on_sql_server() => _sqlServerName.ShouldEqual($"replay-{_tooLong}");
    [Fact] void should_keep_the_name_on_sqlite() => _sqliteName.ShouldEqual($"replay-{_tooLong}");
}
