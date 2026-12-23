using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Net;

namespace MentumLauncher
{
    public enum SpeedTestPhase
    {
        Download,
        Upload,
        Ping,
        Done
    }

    public class SpeedTestProgress
    {
        public SpeedTestPhase Phase { get; set; }
        public double CurrentMbps { get; set; }
        public int SecondsRemaining { get; set; }
    }

    public class SpeedTestResult
    {
        public double DownloadMbps { get; set; }
        public double UploadMbps { get; set; }
        public int PingMs { get; set; }
        public string? Error { get; set; }
    }

    public class SpeedTestManager
    {
        private const int TestSeconds = 10;
        private const int WarmupSeconds = 2;
        private const int Connections = 4;
        private const long MaxBytes = 1_000_000_000; // tope ~1 GB

        private const string DownloadUrl = "https://speed.cloudflare.com/__down?bytes=25000000";
        private const string DownloadUrlFallback = "https://proof.ovh.net/files/100Mb.dat";
        private const string UploadUrl = "https://speed.cloudflare.com/__up";
        private const string PingHost = "1.1.1.1";

        private static readonly HttpClient _client = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        private static bool _userAgentSet = false;

        private static void EnsureUserAgent()
        {
            if (_userAgentSet) return;
            _userAgentSet = true;
            try
            {
                _client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    $"Mentum/{UpdateChecker.GetInformationalVersion()}");
            }
            catch { }
        }

        public async Task<SpeedTestResult> RunAsync(
            IProgress<SpeedTestProgress>? progress,
            CancellationToken ct)
        {
            EnsureUserAgent();
            var result = new SpeedTestResult();

            // Chequeo rápido de conectividad
            if (!await QuickConnectivityCheckAsync(ct))
            {
                if (!ct.IsCancellationRequested)
                    result.Error = "Sin conexión a internet detectada.";
                return result;
            }

            // ── Descarga ──
            progress?.Report(new SpeedTestProgress { Phase = SpeedTestPhase.Download, SecondsRemaining = TestSeconds });
            var (down, downErr) = await MeasureTransferAsync(
                isUpload: false,
                urls: new[] { DownloadUrl, DownloadUrlFallback },
                progress: progress,
                ct: ct);
            if (ct.IsCancellationRequested) return result;
            if (downErr != null) { result.Error = downErr; return result; }
            result.DownloadMbps = down;

            // ── Subida ──
            progress?.Report(new SpeedTestProgress { Phase = SpeedTestPhase.Upload, SecondsRemaining = TestSeconds });
            var (up, upErr) = await MeasureTransferAsync(
                isUpload: true,
                urls: new[] { UploadUrl },
                progress: progress,
                ct: ct);
            if (ct.IsCancellationRequested) return result;
            if (upErr != null) { result.Error = upErr; return result; }
            result.UploadMbps = up;

            // ── Ping ──
            progress?.Report(new SpeedTestProgress { Phase = SpeedTestPhase.Ping });
            result.PingMs = await MeasurePingAsync(ct);

            progress?.Report(new SpeedTestProgress { Phase = SpeedTestPhase.Done });
            return result;
        }

        private async Task<bool> QuickConnectivityCheckAsync(CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(3));
                using var resp = await _client.GetAsync(
                    "https://speed.cloudflare.com/__down?bytes=1000",
                    HttpCompletionOption.ResponseHeadersRead,
                    cts.Token);
                return resp.IsSuccessStatusCode;
            }
            catch { return false; }
        }

        private async Task<(double mbps, string? error)> MeasureTransferAsync(
            bool isUpload,
            string[] urls,
            IProgress<SpeedTestProgress>? progress,
            CancellationToken ct)
        {
            string? lastError = null;
            foreach (var url in urls)
            {
                if (ct.IsCancellationRequested) return (0, "cancelada");
                var (mbps, error) = await MeasureSingleUrlAsync(isUpload, url, progress, ct);
                if (ct.IsCancellationRequested) return (0, "cancelada");
                if (error == null) return (mbps, null);
                lastError = error;
            }
            return (0, lastError ?? "error desconocido");
        }

        private async Task<(double mbps, string? error)> MeasureSingleUrlAsync(
            bool isUpload,
            string url,
            IProgress<SpeedTestProgress>? progress,
            CancellationToken ct)
        {
            long totalBytes = 0;
            string? lastError = null;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(TestSeconds + 5)); // safety
            var testCts = cts.Token;

            async Task Worker()
            {
                var downloadBuffer = new byte[65536];
                var uploadChunk = new byte[262144]; // 256 KB

                while (!testCts.IsCancellationRequested)
                {
                    try
                    {
                        if (isUpload)
                        {
                            using var content = new ByteArrayContent(uploadChunk);
                            using var resp = await _client.PostAsync(url, content, testCts).ConfigureAwait(false);
                            resp.EnsureSuccessStatusCode();
                            Interlocked.Add(ref totalBytes, uploadChunk.Length);
                        }
                        else
                        {
                            using var req = new HttpRequestMessage(HttpMethod.Get, url)
                            {
                                Version = HttpVersion.Version11,
                                VersionPolicy = HttpVersionPolicy.RequestVersionExact
                            };
                            using var resp = await _client.SendAsync(
                                req, HttpCompletionOption.ResponseHeadersRead, testCts).ConfigureAwait(false);
                            resp.EnsureSuccessStatusCode();
                            using var stream = await resp.Content.ReadAsStreamAsync(testCts).ConfigureAwait(false);

                            int read;
                            while ((read = await stream.ReadAsync(downloadBuffer, 0, downloadBuffer.Length, testCts).ConfigureAwait(false)) > 0)
                            {
                                if (Interlocked.Add(ref totalBytes, read) >= MaxBytes)
                                {
                                    cts.Cancel();
                                    break;
                                }
                            }
                        }
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        lastError = ex.InnerException?.Message ?? ex.Message;
                        if (Interlocked.Read(ref totalBytes) == 0) break;
                        try { await Task.Delay(200, testCts).ConfigureAwait(false); }
                        catch (OperationCanceledException) { break; }
                    }
                }
            }

            var workers = Enumerable.Range(0, Connections)
                                    .Select(_ => Task.Run(Worker))
                                    .ToArray();

            var sw = Stopwatch.StartNew();
            long bytesAtWarmup = -1;
            double warmupElapsed = 0;
            var samples = new Queue<(double t, long b)>();

            while (!testCts.IsCancellationRequested)
            {
                try { await Task.Delay(250, testCts); }
                catch (OperationCanceledException) { break; }

                double elapsed = sw.Elapsed.TotalSeconds;
                long bytesNow = Interlocked.Read(ref totalBytes);

                if (bytesAtWarmup < 0 && elapsed >= WarmupSeconds)
                {
                    bytesAtWarmup = bytesNow;
                    warmupElapsed = elapsed;
                }

                samples.Enqueue((elapsed, bytesNow));
                while (samples.Count > 1 && elapsed - samples.Peek().t > 1.0)
                    samples.Dequeue();
                var oldest = samples.Peek();
                double dt = elapsed - oldest.t;
                double instMbps = dt > 0 ? (bytesNow - oldest.b) * 8.0 / 1_000_000.0 / dt : 0;

                int left = Math.Max(0, TestSeconds - (int)elapsed);
                progress?.Report(new SpeedTestProgress
                {
                    Phase = isUpload ? SpeedTestPhase.Upload : SpeedTestPhase.Download,
                    CurrentMbps = instMbps,
                    SecondsRemaining = left
                });
            }

            sw.Stop();
            try { await Task.WhenAll(workers); } catch { }

            long finalBytes = Interlocked.Read(ref totalBytes);
            if (finalBytes == 0)
                return (0, lastError ?? "no se recibieron datos");

            double endElapsed = sw.Elapsed.TotalSeconds;
            long measuredBytes = bytesAtWarmup >= 0 ? finalBytes - bytesAtWarmup : finalBytes;
            double measuredSeconds = bytesAtWarmup >= 0 ? endElapsed - warmupElapsed : endElapsed;
            double mbps = measuredSeconds > 0
                ? measuredBytes * 8.0 / 1_000_000.0 / measuredSeconds
                : 0;

            return (mbps, null);
        }

        private async Task<int> MeasurePingAsync(CancellationToken ct)
        {
            try
            {
                using var ping = new System.Net.NetworkInformation.Ping();
                var times = new List<long>();

                for (int i = 0; i < 4; i++)
                {
                    if (ct.IsCancellationRequested) break;
                    try
                    {
                        var reply = await ping.SendPingAsync(PingHost, 2000);
                        if (reply.Status == System.Net.NetworkInformation.IPStatus.Success)
                            times.Add(reply.RoundtripTime);
                    }
                    catch { }

                    if (i < 3)
                    {
                        try { await Task.Delay(100, ct); }
                        catch (OperationCanceledException) { break; }
                    }
                }

                if (times.Count == 0) return -1;
                return (int)times.Average();
            }
            catch { return -1; }
        }
    }
}