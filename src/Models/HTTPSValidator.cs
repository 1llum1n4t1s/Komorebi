using System;
using System.Collections.Generic;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Komorebi.Models;

/// <summary>
/// ホストがHTTPSをサポートしているかを非同期で検証・キャッシュする静的クラス。
/// git URLのプロトコル自動判定に使用される。
/// </summary>
public static class HTTPSValidator
{
    /// <summary>
    /// 指定ホストのHTTPSサポート状況を非同期で検証し、結果をキャッシュする。
    /// 既知のホスト（GitHub、GitLab等）は即座にサポートありと判定する。
    /// </summary>
    /// <param name="host">検証対象のホスト名</param>
    public static void Add(string host)
    {
        lock (_syncLock)
        {
            // Already checked
            if (_hosts.ContainsKey(host))
                return;

            // Temporarily mark as supported to avoid duplicate checks
            _hosts.Add(host, true);

            // Well-known hosts always support HTTPS
            if (host.Contains("github.com", StringComparison.Ordinal) ||
                host.Contains("gitlab", StringComparison.Ordinal) ||
                host.Contains("azure.com", StringComparison.Ordinal) ||
                host.Equals("gitee.com", StringComparison.Ordinal) ||
                host.Equals("bitbucket.org", StringComparison.Ordinal) ||
                host.Equals("gitea.org", StringComparison.Ordinal) ||
                host.Equals("gitcode.com", StringComparison.Ordinal) ||
                IsCodeCommitHost(host))
                return;
        }

        Task.Run(async () =>
        {
            var supported = await ProbeAsync(host, 443, 80, ProbeTimeout).ConfigureAwait(false);

            lock (_syncLock)
            {
                _hosts[host] = supported;
            }
        });
    }

    /// <summary>接続・TLS ハンドシェイクそれぞれの待機上限。</summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// ホストの HTTPS 対応を判定する。
    /// 443 へ接続できて TLS ハンドシェイクが成功すれば対応、接続できてもハンドシェイクが失敗・
    /// 時間切れなら非対応。443 へ接続できない場合は 80 を試し、80 だけ繋がれば非対応（HTTP のみ）、
    /// 80 も繋がらなければネットワーク不通とみなして対応とする。
    /// 80 の確認は 443 の接続試行とは別の <see cref="TcpClient"/> で行う（未完了の接続を抱えたまま再接続しない）。
    /// </summary>
    internal static async Task<bool> ProbeAsync(string host, int httpsPort, int httpPort, TimeSpan timeout)
    {
        using (var client = new TcpClient())
        {
            var connected = false;
            try
            {
                using var connectTimeout = new CancellationTokenSource(timeout);
                await client.ConnectAsync(host, httpsPort, connectTimeout.Token).ConfigureAwait(false);
                connected = true;
            }
            catch
            {
                // 接続不能・時間切れ: 80 の確認へ進む
            }

            if (connected)
            {
                try
                {
                    using var handshakeTimeout = new CancellationTokenSource(timeout);
                    using var ssl = new SslStream(client.GetStream(), false, (s, cert, chain, errs) => true);
                    await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, handshakeTimeout.Token)
                        .ConfigureAwait(false);
                    return ssl.IsAuthenticated; // Hand-shake succeeded
                }
                catch
                {
                    return false; // 443 は開いているが TLS が成立しない
                }
            }
        }

        try
        {
            using var client = new TcpClient();
            using var connectTimeout = new CancellationTokenSource(timeout);
            await client.ConnectAsync(host, httpPort, connectTimeout.Token).ConfigureAwait(false);
            return false; // 80 のみ到達できる: HTTP のみのホスト
        }
        catch
        {
            return true; // どちらにも繋がらない: ネットワーク不通とみなし HTTPS 対応として扱う
        }
    }

    /// <summary>
    /// 指定ホストがHTTPSをサポートしているかどうかを取得する
    /// </summary>
    /// <param name="host">対象のホスト名</param>
    /// <returns>HTTPSサポートしている場合はtrue</returns>
    public static bool IsSupported(string host)
    {
        lock (_syncLock)
        {
            if (_hosts.TryGetValue(host, out var supported))
                return supported;

            return false;
        }
    }

    /// <summary>AWS CodeCommitのHTTPS Git接続ホストかどうかを判定する。</summary>
    private static bool IsCodeCommitHost(string host)
    {
        if (!(host.EndsWith(".amazonaws.com", StringComparison.Ordinal) ||
            host.EndsWith(".amazonaws.com.cn", StringComparison.Ordinal)))
            return false;

        return host.StartsWith("git-codecommit.", StringComparison.Ordinal) ||
            host.StartsWith("codecommit.", StringComparison.Ordinal) ||
            host.StartsWith("git-codecommit-fips.", StringComparison.Ordinal) ||
            host.StartsWith("codecommit-fips.", StringComparison.Ordinal);
    }

    /// <summary>スレッドセーフなアクセスのための排他ロック</summary>
    private static Lock _syncLock = new();
    /// <summary>ホスト名とHTTPSサポート状況のキャッシュ</summary>
    private static Dictionary<string, bool> _hosts = new();
}
