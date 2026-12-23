/*
 * SonarLint for Visual Studio
 * Copyright (C) SonarSource Sàrl
 * mailto:info AT sonarsource DOT com
 *
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU Lesser General Public
 * License as published by the Free Software Foundation; either
 * version 3 of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
 * Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License
 * along with this program; if not, write to the Free Software Foundation,
 * Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.
 */

using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests.LocalBinaries;

/// <summary>
/// Stands in for binaries.sonarsource.com: it serves the analyzers that SLCore downloads on demand from their copies on Repox.
/// The requested path holds the artifact and its version, so no version is pinned here. SLCore verifies what it downloads
/// against the signatures and hashes it bundles, so these have to be the genuine files.
/// </summary>
internal sealed class LocalBinariesServer : IDisposable
{
    private const string RepoxUrl = "https://repox.jfrog.io/artifactory/sonarsource";

    private static readonly Dictionary<string, string> GroupIdsByArtifactId = new()
    {
        { "sonar-cfamily-plugin", "com.sonarsource.cpp" },
        { "sonar-csharp-plugin", "org.sonarsource.dotnet" },
        { "sonar-go-plugin", "org.sonarsource.go" },
        { "sonar-html-plugin", "org.sonarsource.html" },
        { "sonar-iac-plugin", "org.sonarsource.iac" },
        { "sonar-javascript-plugin-zip", "org.sonarsource.javascript" },
        { "sonar-kotlin-plugin", "org.sonarsource.kotlin" },
        { "sonar-php-plugin", "org.sonarsource.php" },
        { "sonar-python-plugin", "org.sonarsource.python" },
        { "sonar-ruby-plugin", "org.sonarsource.slang" },
        { "sonar-text-plugin", "org.sonarsource.text" },
        { "sonar-vbnet-plugin", "org.sonarsource.dotnet" },
        { "sonar-xml-plugin", "org.sonarsource.xml" },
        { "sonarlint-omnisharp-plugin-zip", "org.sonarsource.sonarlint.omnisharp" }
    };

    private static readonly Regex VersionPattern = new(@"^\d+(\.\d+)*$", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Lazy<LocalBinariesServer> SharedInstance = new(CreateShared);

    private readonly HttpClient httpClient;
    private readonly string cacheDirectory;
    private readonly HttpListener listener;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> downloadLocks = new();

    internal LocalBinariesServer(HttpClient httpClient, string cacheDirectory)
    {
        this.httpClient = httpClient;
        this.cacheDirectory = cacheDirectory;

        (listener, Url) = StartListener();
        _ = Task.Run(AcceptRequestsAsync);
    }

    /// <summary>
    /// The server shared by all the tests of the run.
    /// </summary>
    public static LocalBinariesServer Shared => SharedInstance.Value;

    /// <summary>
    /// The base URL to use instead of https://binaries.sonarsource.com
    /// </summary>
    public string Url { get; }

    public void Dispose()
    {
        listener.Close();
        httpClient.Dispose();
    }

    private static LocalBinariesServer CreateShared()
    {
        var user = Environment.GetEnvironmentVariable("ARTIFACTORY_USER");
        var password = Environment.GetEnvironmentVariable("ARTIFACTORY_PASSWORD");
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException("The ARTIFACTORY_USER and ARTIFACTORY_PASSWORD environment variables are needed to download the analyzers from Repox");
        }

        var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}")));
        var cacheDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SLVS_Test_Binaries");
        return new LocalBinariesServer(httpClient, cacheDirectory);
    }

    private static (HttpListener Listener, string Url) StartListener()
    {
        const int maxAttempts = 5;
        for (var attempt = 1;; attempt++)
        {
            var url = $"http://{IPAddress.Loopback}:{FindFreePort()}";
            var httpListener = new HttpListener();
            httpListener.Prefixes.Add(url + "/");
            try
            {
                httpListener.Start();
                return (httpListener, url);
            }
            catch (HttpListenerException) when (attempt < maxAttempts)
            {
                // another process took the port after it was found free
                httpListener.Close();
            }
        }
    }

    private static int FindFreePort()
    {
        var tcpListener = new TcpListener(IPAddress.Loopback, 0);
        tcpListener.Start();
        var port = ((IPEndPoint)tcpListener.LocalEndpoint).Port;
        tcpListener.Stop();
        return port;
    }

    private async Task AcceptRequestsAsync()
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                return; // the server was disposed
            }

            _ = Task.Run(() => HandleRequestAsync(context));
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        var path = context.Request.Url.AbsolutePath;
        var response = context.Response;
        try
        {
            if (!await TryServeAsync(path, response))
            {
                Console.WriteLine($"[{nameof(LocalBinariesServer)}] Unknown path: {path}");
                response.StatusCode = (int)HttpStatusCode.NotFound;
            }

            response.Close();
        }
        catch (Exception e)
        {
            Console.WriteLine($"[{nameof(LocalBinariesServer)}] Could not serve {path}: {e}");
            response.Abort();
        }
    }

    private async Task<bool> TryServeAsync(string path, HttpListenerResponse response)
    {
        // /Distribution/<artifactId>/<artifactId>-<version>.jar
        // /Distribution/<artifactId>/<artifactId>-<version>/<plugin or resources>/<file in the ZIP>
        var segments = Uri.UnescapeDataString(path).Trim('/').Split('/');
        if (segments.Length < 3
            || segments[0] is not ("Distribution" or "CommercialDistribution")
            || !GroupIdsByArtifactId.TryGetValue(segments[1], out var groupId))
        {
            return false;
        }

        var artifactId = segments[1];
        var isJar = segments.Length == 3 && segments[2].EndsWith(".jar", StringComparison.Ordinal);
        var name = isJar ? segments[2].Substring(0, segments[2].Length - ".jar".Length) : segments[2];
        if (!name.StartsWith(artifactId + "-", StringComparison.Ordinal))
        {
            return false;
        }

        var version = name.Substring(artifactId.Length + 1);
        if (!VersionPattern.IsMatch(version))
        {
            return false;
        }

        if (isJar)
        {
            using var jar = File.OpenRead(await DownloadAsync(groupId, artifactId, version, "jar"));
            response.ContentLength64 = jar.Length;
            await jar.CopyToAsync(response.OutputStream);
            return true;
        }

        if (segments.Length < 5 || segments[3] is not ("plugin" or "resources"))
        {
            return false;
        }

        using var zip = ZipFile.OpenRead(await DownloadAsync(groupId, artifactId, version, "zip"));
        var entry = zip.GetEntry(string.Join("/", segments.Skip(3)));
        if (entry is null)
        {
            return false;
        }

        response.ContentLength64 = entry.Length;
        using var content = entry.Open();
        await content.CopyToAsync(response.OutputStream);
        return true;
    }

    private async Task<string> DownloadAsync(string groupId, string artifactId, string version, string extension)
    {
        var fileName = $"{artifactId}-{version}.{extension}";
        var file = Path.Combine(cacheDirectory, fileName);
        var downloadLock = downloadLocks.GetOrAdd(fileName, _ => new SemaphoreSlim(1, 1));
        await downloadLock.WaitAsync();
        try
        {
            if (File.Exists(file))
            {
                return file;
            }

            var url = $"{RepoxUrl}/{groupId.Replace('.', '/')}/{artifactId}/{version}/{fileName}";
            using var download = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            download.EnsureSuccessStatusCode();

            Directory.CreateDirectory(cacheDirectory);
            // written aside then renamed, so an interrupted run never leaves a partial file in the cache
            var temporaryFile = $"{file}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var target = File.Create(temporaryFile))
                {
                    await download.Content.CopyToAsync(target);
                }

                File.Move(temporaryFile, file);
            }
            catch
            {
                File.Delete(temporaryFile);
                throw;
            }

            return file;
        }
        finally
        {
            downloadLock.Release();
        }
    }
}
