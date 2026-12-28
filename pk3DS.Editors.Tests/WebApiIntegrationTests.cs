using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using pk3DS.Mac.Web;

namespace pk3DS.Editors.Tests;

/// <summary>
/// Real HTTP integration tests against the <see cref="WebAppHost"/> pipeline on an ephemeral
/// loopback port, verifying middleware error translation, editor endpoints, and extraction jobs.
/// </summary>
public sealed class WebApiIntegrationTests : IAsyncLifetime
{
    private WebApplication? _app;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        _app = WebAppHost.Build(["--urls", "http://127.0.0.1:0"], "http://127.0.0.1:0", requireWebRoot: false);
        await _app.StartAsync();
        var baseAddress = new Uri(_app.Urls.Single());
        _client = new HttpClient { BaseAddress = baseAddress };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private HttpClient Client => _client ?? throw new InvalidOperationException("Test server not started.");

    [Fact]
    public async Task HealthEndpointReturnsOk()
    {
        using var response = await Client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", document.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task WorkspaceExceptionMiddlewareTranslatesInvalidWorkspaceToBadRequest()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"pk3ds-missing-{Guid.NewGuid():N}");

        using var response = await Client.PostAsJsonAsync("/api/workspace/inspect", new WorkspaceRequest(missingPath));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement.GetProperty("error").GetString();
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.Contains("no existe", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WorkspaceExceptionMiddlewareTranslatesEmptyWorkspacePathToBadRequest()
    {
        using var response = await Client.PostAsJsonAsync("/api/workspace/inspect", new WorkspaceRequest(""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement.GetProperty("error").GetString();
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.Contains("carpeta", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task XyWorkspaceInspectReadAndLayeredFsExportWorkOverHttp()
    {
        using var workspace = new SyntheticXyWorkspace(speciesCount: 18);

        using var inspectResponse = await Client.PostAsJsonAsync("/api/workspace/inspect", new WorkspaceRequest(workspace.Root));
        Assert.Equal(HttpStatusCode.OK, inspectResponse.StatusCode);
        var inspect = await inspectResponse.Content.ReadFromJsonAsync<InspectResponse>();
        Assert.NotNull(inspect);
        Assert.Equal("XY", inspect.GameVersion);
        Assert.True(inspect.IsComplete);

        using var entryResponse = await Client.PostAsJsonAsync(
            "/api/editors/personal/entry",
            new PersonalEntryRequest(workspace.RomFs, SpeciesIndex: 1));
        Assert.Equal(HttpStatusCode.OK, entryResponse.StatusCode);
        var entry = await entryResponse.Content.ReadFromJsonAsync<PersonalEntryResponse>();
        Assert.NotNull(entry);
        Assert.Equal(1, entry.SpeciesIndex);
        Assert.Equal(6, entry.Stats.Length);

        using var exportResponse = await Client.PostAsJsonAsync(
            "/api/editors/personal/export",
            new PersonalExportRequest(
                workspace.RomFs, workspace.OutputDirectory, SyntheticWorkspace.TitleId,
                SpeciesIndex: 1,
                Stats: [55, 55, 55, 55, 55, 55],
                Types: [0, 0],
                CatchRate: 45,
                Abilities: [1, 0, 0],
                Items: [0, 0, 0],
                EggGroups: [1, 1]));
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        var export = await exportResponse.Content.ReadFromJsonAsync<ExportResult>();
        Assert.NotNull(export);
        Assert.True(File.Exists(export.ZipPath));
        Assert.EndsWith(".zip", export.ZipPath, StringComparison.OrdinalIgnoreCase);
        ExportAssertions.AssertContainsChangedFiles(export);
    }

    [Fact]
    public async Task SunMoonWorkspaceInspectReadAndLayeredFsExportWorkOverHttp()
    {
        using var workspace = new SyntheticSunMoonWorkspace();

        using var inspectResponse = await Client.PostAsJsonAsync("/api/workspace/inspect", new WorkspaceRequest(workspace.Root));
        Assert.Equal(HttpStatusCode.OK, inspectResponse.StatusCode);
        var inspect = await inspectResponse.Content.ReadFromJsonAsync<InspectResponse>();
        Assert.NotNull(inspect);
        Assert.Equal("SM", inspect.GameVersion);
        Assert.True(inspect.IsComplete);

        using var moveResponse = await Client.PostAsJsonAsync(
            "/api/editors/moves/entry",
            new MoveEntryRequest(workspace.RomFs, MoveIndex: 1));
        Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);
        var move = await moveResponse.Content.ReadFromJsonAsync<MoveEntryResponse>();
        Assert.NotNull(move);
        Assert.Equal(1, move.MoveIndex);

        using var exportResponse = await Client.PostAsJsonAsync(
            "/api/editors/moves/export",
            new MoveExportRequest(
                workspace.RomFs, workspace.OutputDirectory, SyntheticWorkspace.TitleId,
                MoveIndex: 1, Type: 3, Category: 2, Power: 80, Accuracy: 95, PP: 15, Priority: 1));
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        var export = await exportResponse.Content.ReadFromJsonAsync<ExportResult>();
        Assert.NotNull(export);
        Assert.True(File.Exists(export.ZipPath));
        Assert.EndsWith(".zip", export.ZipPath, StringComparison.OrdinalIgnoreCase);
        ExportAssertions.AssertContainsChangedFiles(export);
    }

    [Fact]
    public async Task ExtractionJobEndpointsReturnNotFoundForUnknownJobAndTrackFailedExtraction()
    {
        using var missingResponse = await Client.GetAsync("/api/workspace/extract/jobs/nonexistent-job-id");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        var tempRoot = Path.Combine(Path.GetTempPath(), $"pk3ds-extract-job-{Guid.NewGuid():N}");
        var missingInput = Path.Combine(tempRoot, "missing.cxi");
        var outputDir = Path.Combine(tempRoot, "out");
        try
        {
            using var createResponse = await Client.PostAsJsonAsync(
                "/api/workspace/extract/jobs",
                new ExtractProjectRequest(missingInput, outputDir));
            Assert.Equal(HttpStatusCode.Accepted, createResponse.StatusCode);

            var created = await createResponse.Content.ReadFromJsonAsync<ExtractProjectJobCreated>();
            Assert.NotNull(created);
            Assert.False(string.IsNullOrWhiteSpace(created.JobId));
            Assert.Equal($"/api/workspace/extract/jobs/{created.JobId}", created.StatusUrl);

            ExtractProjectJobStatus? status = null;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var pollResponse = await Client.GetAsync(created.StatusUrl);
                Assert.Equal(HttpStatusCode.OK, pollResponse.StatusCode);
                status = await pollResponse.Content.ReadFromJsonAsync<ExtractProjectJobStatus>();
                if (status is not null && status.Status is "completed" or "failed")
                    break;
                await Task.Delay(25);
            }

            Assert.NotNull(status);
            Assert.Equal("failed", status.Status);
            Assert.False(string.IsNullOrWhiteSpace(status.Error));
            Assert.Null(status.Result);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
