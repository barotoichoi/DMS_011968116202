using System.Diagnostics;
using System.Text.Json;
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
bool qa = args.Contains("--qa");
int port = qa ? 51936 : 51935;
string host = "127.0.0.1:" + port, url = "http://" + host;
var dir = Path.Combine(qa ? Path.GetTempPath() : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), qa ? "UniDesk-QA-Integrated" : "UniDesk-MySQL");
Directory.CreateDirectory(dir);
void Open()
{
    if (qa) return;
    foreach (var path in new[]{
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe"),
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Microsoft","Edge","Application","msedge.exe")
 })
    {
        if (!File.Exists(path)) continue;
        Process.Start(new ProcessStartInfo(path) { ArgumentList = { "--app=" + url + "/#lab", "--start-maximized" } });
        return;
    }
    Process.Start(new ProcessStartInfo(url + "/#lab") { UseShellExecute = true });
}
using var single = new Mutex(true, "Local\\UniDeskLocal" + port, out bool first);
if (!first) { Open(); return; }
var builder = WebApplication.CreateBuilder(Array.Empty<string>());
builder.Logging.ClearProviders(); builder.WebHost.UseUrls(url);
var app = builder.Build();
using var lab = new Lab(dir);
Directory.CreateDirectory("KetQua");
app.Use(async (ctx, next) =>
{
    var req = ctx.Request;
    if (req.Host.Value != host || (req.Method == "POST" && (req.Headers.Origin != url || req.Headers["X-UniDesk"] != "lab"))) { ctx.Response.StatusCode = 403; return; }
    ctx.Response.Headers.CacheControl = "no-store"; ctx.Response.Headers["X-Frame-Options"] = "DENY"; ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    lab.last = DateTime.UtcNow; await next();
});
app.MapGet("/", () => Results.File(Path.GetFullPath("UniDesk.html"), "text/html; charset=utf-8"));
app.MapGet("/tong-hop.html", () => lab.summary is string f ? Results.File(Path.GetFullPath(f), "text/html; charset=utf-8") : Results.NotFound());
app.MapGet("/{n:int}/{file}", (int n, string file) =>
{
    lock (lab.gate)
    {
        if (file is not ("base.sql" or "bao-cao.html" or "replay.sql" or "binlog.txt" or "minh-chung.txt") || !lab.reports.TryGetValue(n, out var folder)) return Results.NotFound();
        var f = Path.GetFullPath(Path.Combine(folder, file)); if (!File.Exists(f)) return Results.NotFound();
        return Results.File(f, file.EndsWith(".html") ? "text/html; charset=utf-8" : "text/plain; charset=utf-8", file.EndsWith(".sql") ? file : null);
    }
});
app.MapPost("/{**action}", async (HttpContext ctx, string action) =>
{
    try
    {
        if (ctx.Request.ContentLength > 2500000) return Results.BadRequest();
        Change? change = action == "save" ? await ctx.Request.ReadFromJsonAsync<Change>() : null;
        lock (lab.gate)
        {
            string[] paths = action.Split('/');
            switch (paths)
            {
                case ["catalog"]: return Results.Text(lab.CatalogJson, "application/json");
                case ["reset-preview"]: return Results.Text(lab.ResetSampleJson, "application/json");
                case ["state"]: break;
                case ["save"] when change != null: lab.Save(change); break;
                case ["start", var n] when int.TryParse(n, out var i) && i >= 0 && i <= 3: lab.Start(i); break;
                case ["stop"]: lab.Stop(); break;
                case ["shutdown"] when !lab.busy: app.Lifetime.StopApplication(); break;
                case ["next", var run, var step]: lab.Next(int.Parse(run), int.Parse(step), ctx.Request.Headers["X-Clock"].ToString()); break;
                default: return Results.NotFound();
            }
            return Results.Text(JsonSerializer.Serialize(lab.State()), "application/json");
        }
    }
    catch (Exception e) { return Results.Text(e.Message, "text/plain", statusCode: 409); }
});
await app.StartAsync();
Console.WriteLine(url); Open();
while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
{
    await Task.Delay(1000);
    lock (lab.gate) { if (!lab.busy && DateTime.UtcNow - lab.last > TimeSpan.FromHours(1)) break; }
}
lock (lab.gate) lab.Stop();
while (lab.busy) await Task.Delay(100);
await app.StopAsync();
