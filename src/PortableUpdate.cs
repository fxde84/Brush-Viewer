using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace BrushViewer
{
    internal static class PortableUpdate
    {
        private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = TimeSpan.FromSeconds(60),
                MaxResponseContentBufferSize = 32 * 1024 * 1024
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FX-Brush-Viewer");
            return client;
        });

        internal static async Task<byte[]> DownloadAsync(ReleaseUpdate release, CancellationToken token, HttpClient client = null)
        {
            if (release.Download == null) throw new InvalidDataException();
            client = client ?? Client.Value;
            var url = release.Download;
            for (int hop = 0; hop < 2; hop++)
            {
                using (var response = await client.GetAsync(url, token).ConfigureAwait(false))
                {
                    if (hop == 0 && (int)response.StatusCode == 302)
                    {
                        url = response.Headers.Location;
                        if (url == null || !url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps ||
                            !url.IsDefaultPort || url.UserInfo.Length != 0 || url.Host != "release-assets.githubusercontent.com")
                            throw new InvalidDataException();
                        continue;
                    }
                    response.EnsureSuccessStatusCode();
                    byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    using (var input = new MemoryStream(data)) Verify(input, release.Sha256);
                    return data;
                }
            }
            throw new InvalidDataException();
        }

        private static void Verify(Stream stream, string expected)
        {
            using (var hash = SHA256.Create())
            {
                string actual = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
                if (!String.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
            }
        }

        internal static void Restart(string path)
        {
            using (var process = Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path)
            }))
            {
                if (process == null) throw new InvalidOperationException();
            }
        }

        // Windows permits renaming a running image on the same volume. Never overwrite another copy or an old backup.
        internal static void Install(ReleaseUpdate release, byte[] data, string path, Action<string> restart)
        {
            if (release.Download == null) throw new InvalidDataException();
            string stage = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
            string backup = path + "." + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".bak";
            var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (output)
                {
                    output.Write(data, 0, data.Length);
                    output.Flush(true);
                }
                using (var file = File.OpenRead(stage))
                {
                    Verify(file, release.Sha256);
                    var info = FileVersionInfo.GetVersionInfo(stage);
                    if (info.ProductName != Program.AppName || info.ProductVersion != release.VersionLabel)
                        throw new InvalidDataException();
                }
                // Refuse to replace an EXE already updated by another instance.
                var current = FileVersionInfo.GetVersionInfo(path);
                if (current.ProductName != Program.AppName || current.ProductVersion != ReleaseUpdateChecker.AppVersion)
                    throw new IOException(AppText.Get("UpdateChanged"));
                File.Move(path, backup);
                bool moved = false;
                try
                {
                    File.Move(stage, path);
                    moved = true;
                    using (var installed = File.OpenRead(path))
                    {
                        Verify(installed, release.Sha256);
                        restart(path);
                    }
                }
                catch
                {
                    try
                    {
                        if (moved) File.Move(path, stage);
                        File.Move(backup, path);
                    }
                    catch (Exception ex)
                    {
                        throw new IOException(AppText.Get("RestoreBackup", backup), ex);
                    }
                    throw;
                }
            }
            finally
            {
                if (File.Exists(stage)) File.Delete(stage);
            }
        }
    }
}
