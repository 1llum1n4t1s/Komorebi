using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Komorebi.Models;

namespace Komorebi.Tests.Models;

/// <summary>
/// HTTPSValidator の判定表（443 成功→対応、443 は開くが TLS 不成立→非対応、
/// 443 不通かつ 80 のみ成功→非対応、両方不通→対応）をループバックで検証する。
/// </summary>
public class HTTPSValidatorTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(2);

    /// <summary>誰も待ち受けていないポートを得る（取得後すぐ閉じる）。</summary>
    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static TcpListener Listen()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    [Fact]
    public async Task Probe_TlsHandshakeSucceeds_IsSupported()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // SslStream のサーバー側は秘密鍵が永続化された証明書を要求するため、PFX を経由する
        using var cert = X509CertificateLoader.LoadPkcs12(created.Export(X509ContentType.Pfx), null);
        var listener = Listen();
        try
        {
            var server = Task.Run(async () =>
            {
                using var accepted = await listener.AcceptTcpClientAsync();
                using var ssl = new SslStream(accepted.GetStream());
                await ssl.AuthenticateAsServerAsync(cert);
            }, TestContext.Current.CancellationToken);

            var supported = await HTTPSValidator.ProbeAsync("127.0.0.1", PortOf(listener), ClosedPort(), s_timeout);
            await server.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.True(supported);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Probe_HttpsPortOpenButNoTls_IsNotSupported()
    {
        // 443 は接続できるが TLS を話さない（応答しない）: 80 の確認へ進まず非対応
        var https = Listen();
        var http = Listen();
        try
        {
            var supported = await HTTPSValidator.ProbeAsync("127.0.0.1", PortOf(https), PortOf(http), TimeSpan.FromMilliseconds(500));

            Assert.False(supported);
        }
        finally
        {
            https.Stop();
            http.Stop();
        }
    }

    [Fact]
    public async Task Probe_OnlyHttpPortReachable_IsNotSupported()
    {
        var http = Listen();
        try
        {
            var supported = await HTTPSValidator.ProbeAsync("127.0.0.1", ClosedPort(), PortOf(http), s_timeout);

            Assert.False(supported);
        }
        finally
        {
            http.Stop();
        }
    }

    [Fact]
    public async Task Probe_NeitherPortReachable_AssumesSupported()
    {
        // 接続拒否（以前は Wait が例外を投げて非対応になっていた）
        var supported = await HTTPSValidator.ProbeAsync("127.0.0.1", ClosedPort(), ClosedPort(), s_timeout);

        Assert.True(supported);
    }
}
