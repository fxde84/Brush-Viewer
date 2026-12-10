using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace BrushViewer
{
    internal sealed class ReleaseUpdate
    {
        public ReleaseUpdate(string tag)
        {
            VersionLabel = tag.TrimStart('v', 'V');
            Page = new Uri("https://github.com/fxde84/Brush-Viewer/releases/tag/" + Uri.EscapeDataString(tag));
        }

        public string VersionLabel { get; private set; }
        public Uri Page { get; private set; }
    }

    internal sealed class ReleaseUpdateChecker
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/fxde84/Brush-Viewer/releases/latest";
        private static readonly Lazy<HttpClient> GitHubClient = new Lazy<HttpClient>(CreateClient);
        private static readonly Regex VersionTag = new Regex(
            @"\A[vV]?(?<core>(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))" +
            @"(?<prerelease>-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");
        private readonly HttpClient client;
        private readonly string runningVersion;

        internal ReleaseUpdateChecker() : this(null,
            typeof(ReleaseUpdateChecker).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion) { }

        internal ReleaseUpdateChecker(HttpClient client, string runningVersion)
        {
            this.client = client;
            this.runningVersion = runningVersion;
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = TimeSpan.FromSeconds(6),
                MaxResponseContentBufferSize = 2 * 1024 * 1024
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FX-Brush-Viewer");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        internal async Task<ReleaseUpdate> FindUpdateAsync(CancellationToken cancellationToken)
        {
            Version current;
            bool currentIsPrerelease;
            if (!TryReadVersion(runningVersion, out current, out currentIsPrerelease)) return null;

            try
            {
                using (var response = await (client ?? GitHubClient.Value).GetAsync(LatestReleaseApi, cancellationToken).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode || response.Content == null) return null;
                    using (var body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        var release = (GitHubRelease)new DataContractJsonSerializer(typeof(GitHubRelease)).ReadObject(body);
                        Version latest;
                        bool latestIsPrerelease;
                        if (release == null || release.Draft || release.Prerelease ||
                            !TryReadVersion(release.Tag, out latest, out latestIsPrerelease) || latestIsPrerelease)
                            return null;

                        return latest > current || (latest == current && currentIsPrerelease)
                            ? new ReleaseUpdate(release.Tag) : null;
                    }
                }
            }
            catch (HttpRequestException) { return null; }
            catch (OperationCanceledException) { return null; }
            catch (IOException) { return null; }
            catch (SerializationException) { return null; }
            catch (XmlException) { return null; }
        }

        private static bool TryReadVersion(string label, out Version version, out bool prerelease)
        {
            var match = VersionTag.Match(label ?? String.Empty);
            prerelease = match.Groups["prerelease"].Success;
            return Version.TryParse(match.Groups["core"].Value, out version);
        }

        [DataContract]
        private sealed class GitHubRelease
        {
            [DataMember(Name = "tag_name", IsRequired = true)]
            public string Tag { get; set; }
            [DataMember(Name = "draft", IsRequired = true)]
            public bool Draft { get; set; }
            [DataMember(Name = "prerelease", IsRequired = true)]
            public bool Prerelease { get; set; }
        }
    }
}