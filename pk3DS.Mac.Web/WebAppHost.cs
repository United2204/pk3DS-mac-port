using Microsoft.Extensions.FileProviders;
using pk3DS.Editors;

namespace pk3DS.Mac.Web;

/// <summary>Builds and configures the pk3DS Mac Web application pipeline.</summary>
public static class WebAppHost
{
    public static WebApplication Build(string[] args, string address, bool requireWebRoot = true)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddSingleton<IFolderPicker, MacFolderPicker>();
        builder.Services.AddSingleton<IFilePicker, MacFilePicker>();
        builder.Services.AddSingleton<ExtractionJobService>();

        var app = builder.Build();
        Configure(app, address, requireWebRoot);
        return app;
    }

    public static void Configure(WebApplication app, string address, bool requireWebRoot = true)
    {
        // Every editor failure is translated here, so the endpoints below carry no error handling.
        app.UseMiddleware<WorkspaceExceptionMiddleware>();
        var webRoot = new[]
        {
            app.Environment.WebRootPath,
            Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
            Path.Combine(app.Environment.ContentRootPath, "pk3DS.Mac.Web", "wwwroot"),
            Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        }
        .Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
        .Select(path => Path.GetFullPath(path!))
        .FirstOrDefault();

        if (webRoot is not null)
        {
            app.Environment.WebRootPath = webRoot;
            app.Environment.WebRootFileProvider = new PhysicalFileProvider(webRoot);
            // Keep the existing HTML editors available under a stable prefix while the React shell
            // takes over navigation. The iframe bridge uses this prefix to preserve old tools safely.
            app.UseStaticFiles(new StaticFileOptions
            {
                RequestPath = "/legacy",
                FileProvider = new PhysicalFileProvider(webRoot),
            });
            app.UseStaticFiles();
            app.MapGet("/", () => Results.Redirect("/app/"));
            app.MapFallbackToFile("/app/{*path:nonfile}", "app/index.html");
        }
        else if (requireWebRoot)
        {
            throw new DirectoryNotFoundException("No se encontró pk3DS.Mac.Web/wwwroot.");
        }

        app.MapGet("/api/health", () => Results.Ok(new { status = "ok", address }));

        app.MapWorkspaceEndpoints();
        app.MapEditorEndpoints();
        app.MapPost("/api/jobs/randomize", (RandomizeRequest request) => Results.Ok(RandomizerService.Randomize(request)));
    }
}
