// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using System.Security.Cryptography.X509Certificates;
namespace Cratis.Chronicle.Server.for_ReloadingCertificate.when_getting_current;

public class and_the_file_becomes_unreadable_then_valid_again : given.a_reloading_certificate
{
    X509Certificate2 _whileMissing;
    int _failuresAfterTwoRefreshes;
    X509Certificate2 _recovered;

    void Establish() => File.Delete(_path);

    void Because()
    {
        _certificate.Refresh();
        _certificate.Refresh();
        _whileMissing = _certificate.Current;
        _failuresAfterTwoRefreshes = _failures;
        Write(_second);
        _certificate.Refresh();
        _recovered = _certificate.Current;
    }

    [Fact] void should_keep_the_current_certificate_while_unreadable() => _whileMissing.Thumbprint.ShouldEqual(_first.Thumbprint);
    [Fact] void should_report_the_unreadable_file_once() => _failuresAfterTwoRefreshes.ShouldEqual(1);
    [Fact] void should_count_the_failure() => _certificate.Failures.ShouldEqual(1L);
    [Fact] void should_recover_with_the_new_certificate() => _recovered.Thumbprint.ShouldEqual(_second.Thumbprint);
}
