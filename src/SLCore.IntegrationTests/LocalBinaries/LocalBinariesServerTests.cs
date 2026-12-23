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

using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace SonarLint.VisualStudio.SLCore.IntegrationTests.LocalBinaries;

[TestClass]
public class LocalBinariesServerTests
{
    private const string Repox = "https://repox.jfrog.io/artifactory/sonarsource";

    private readonly FakeRepox repox = new();
    private string cacheDirectory;
    private LocalBinariesServer testSubject;
    private HttpClient client;

    public TestContext TestContext { get; set; }

    [TestInitialize]
    public void TestInitialize()
    {
        cacheDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        testSubject = new LocalBinariesServer(new HttpClient(repox), cacheDirectory);
        client = new HttpClient();
    }

    [TestCleanup]
    public void TestCleanup()
    {
        client.Dispose();
        testSubject.Dispose();
        if (Directory.Exists(cacheDirectory))
        {
            Directory.Delete(cacheDirectory, true);
        }
    }

    [TestMethod]
    public async Task Jar_IsDownloadedFromRepoxOnce()
    {
        const string repoxUrl = $"{Repox}/com/sonarsource/cpp/sonar-cfamily-plugin/1.2.3/sonar-cfamily-plugin-1.2.3.jar";
        repox.Files[repoxUrl] = Encoding.UTF8.GetBytes("jar content");
        var url = $"{testSubject.Url}/CommercialDistribution/sonar-cfamily-plugin/sonar-cfamily-plugin-1.2.3.jar";

        (await client.GetStringAsync(url)).Should().Be("jar content");
        (await client.GetStringAsync(url)).Should().Be("jar content");

        repox.Requests.Should().BeEquivalentTo(repoxUrl);
    }

    [TestMethod]
    public async Task ZipPlugin_ServesTheFilesOfTheZip()
    {
        repox.Files[$"{Repox}/org/sonarsource/javascript/sonar-javascript-plugin-zip/1.2.3/sonar-javascript-plugin-zip-1.2.3.zip"] =
            CreateZip(("plugin/sonar-javascript-plugin-zip-1.2.3.jar", "plugin content"), ("resources/win-x64/node.exe.xz", "node content"));
        var baseUrl = $"{testSubject.Url}/Distribution/sonar-javascript-plugin-zip/sonar-javascript-plugin-zip-1.2.3";

        (await client.GetStringAsync($"{baseUrl}/plugin/sonar-javascript-plugin-zip-1.2.3.jar")).Should().Be("plugin content");
        (await client.GetStringAsync($"{baseUrl}/resources/win-x64/node.exe.xz")).Should().Be("node content");
        (await client.GetAsync($"{baseUrl}/resources/missing", TestContext.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        repox.Requests.Should().HaveCount(1);
    }

    [TestMethod]
    [DataRow("/Distribution/sonar-unknown-plugin/sonar-unknown-plugin-1.2.3.jar")]
    [DataRow("/Distribution/sonar-text-plugin/sonar-xml-plugin-1.2.3.jar")]
    [DataRow("/Distribution/sonar-text-plugin/sonar-text-plugin-latest.jar")]
    [DataRow("/Other/sonar-text-plugin/sonar-text-plugin-1.2.3.jar")]
    public async Task UnknownPath_NotFound(string path)
    {
        var response = await client.GetAsync(testSubject.Url + path, TestContext.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        repox.Requests.Should().BeEmpty();
    }

    [TestMethod]
    public async Task InterruptedDownload_LeavesNothingInTheCache()
    {
        repox.InterruptedFiles.Add($"{Repox}/org/sonarsource/text/sonar-text-plugin/1.2.3/sonar-text-plugin-1.2.3.jar", TestContext.CancellationToken);

        try
        {
            await client.GetAsync($"{testSubject.Url}/Distribution/sonar-text-plugin/sonar-text-plugin-1.2.3.jar", TestContext.CancellationToken);
        }
        catch (HttpRequestException)
        {
            // the server drops the connection, what the client sees of it depends on the platform
        }

        // not a count: the .NET Framework client retries when the connection is dropped
        repox.Requests.Should().NotBeEmpty();
        Directory.GetFiles(cacheDirectory).Should().BeEmpty();
    }

    private static byte[] CreateZip(params (string Name, string Content)[] files)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class FakeRepox : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public HashSet<string> InterruptedFiles { get; } = [];

        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri.ToString();
            Requests.Add(url);
            if (InterruptedFiles.Contains(url))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new InterruptedContent() });
            }

            return Task.FromResult(Files.TryGetValue(url, out var content)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class InterruptedContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => throw new IOException("connection lost");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
