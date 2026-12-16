// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_the_reload_callback_keeps_throwing : given.a_refresher
{
    string _recovered;

    async Task Because()
    {
        using var refresher = new ReloadingCertificateRefresher(_reloading, TimeSpan.FromMilliseconds(10), TimeProvider.System, _logger);
        await refresher.StartAsync(CancellationToken.None);
        try
        {
            File.Delete(_path);
            await WaitFor(() => _failedCalls > 0);
            using var replacement = for_ReloadingCertificate.given.TestCertificates.Create("CN=replacement", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
            await File.WriteAllBytesAsync(_path, replacement.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pkcs12, "pw"));
            await WaitFor(() => _reloading.Current.Subject == "CN=replacement");
            _recovered = _reloading.Current.Subject;
        }
        finally
        {
            await refresher.StopAsync(CancellationToken.None);
        }
    }

    [Fact] void should_have_logged_the_failure() => _logger.Entries.Any(_ => _.Level == LogLevel.Error).ShouldBeTrue();
    [Fact] void should_keep_refreshing_afterwards() => _recovered.ShouldEqual("CN=replacement");

    static async Task WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }
}
