using Photino.NET;
using System.Diagnostics;
using System.Drawing;
using System.Net.Sockets;

namespace Pos.Desktop;

class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var baseDir = AppContext.BaseDirectory;
        var apiUrl = Environment.GetEnvironmentVariable("POS_API_URL") ?? "https://localhost:5002";
        var startUrl = Environment.GetEnvironmentVariable("POS_START_URL") ?? apiUrl;
        var devUrl = Environment.GetEnvironmentVariable("POS_DEV_URL");

        using var mutex = new Mutex(true, "Local\\BabAlAwir.Pos.Desktop", out var createdNew);
        if (!createdNew)
        {
            Console.Error.WriteLine("POS Desktop is already running.");
            return 1;
        }

        Process? apiProcess = null;
        try
        {
            if (devUrl is null)
            {
                if (!IsPortOpen(apiUrl))
                {
                    var apiExe = FindApiExe(baseDir);
                    var apiProject = FindApiProject(baseDir);

                    if (apiExe is not null)
                    {
                        apiProcess = StartApiExe(apiExe, apiUrl);
                        WaitForApi(apiUrl, TimeSpan.FromSeconds(40));
                    }
                    else if (apiProject is not null)
                    {
                        apiProcess = StartApiProject(apiProject, apiUrl);
                        WaitForApi(apiUrl, TimeSpan.FromSeconds(40));
                    }
                    else
                    {
                        throw new FileNotFoundException("Could not locate Pos.Api.exe or backend/Pos.Api/Pos.Api.csproj. Set POS_API_URL to a running backend.");
                    }
                }
                startUrl = apiUrl;
            }
            else
            {
                startUrl = devUrl;
            }

            var window = new PhotinoWindow()
                .SetTitle("Bab Al Awir Supermarket POS (AED)")
                .SetUseOsDefaultSize(false)
                .SetSize(new Size(1500, 950))
                .Center()
                .SetResizable(true)
                .SetDevToolsEnabled(false)
                .Load(startUrl);

            window.WaitForClose();
            return 0;
        }
        catch (Exception ex)
        {
            try
            {
                var logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PosSystem", "logs");
                Directory.CreateDirectory(logDir);
                File.AppendAllText(Path.Combine(logDir, "desktop-startup-error.log"), $"[{DateTime.Now:O}] {ex}{Environment.NewLine}");
            }
            catch { /* ignore */ }

            Console.Error.WriteLine("Desktop host failed: " + ex);
            return 1;
        }
        finally
        {
            TryStopProcess(apiProcess);
        }
    }

    static Process StartApiExe(string apiExePath, string apiUrl)
    {
        var psi = new ProcessStartInfo
        {
            FileName = apiExePath,
            WorkingDirectory = Path.GetDirectoryName(apiExePath)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.Environment["ASPNETCORE_URLS"] = apiUrl;
        psi.Environment["Kestrel__Endpoints__Http__Url"] = apiUrl;
        return StartProcess(psi);
    }

    static Process StartApiProject(string apiProjectPath, string apiUrl)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"run --project \"{apiProjectPath}\" --no-launch-profile --urls \"{apiUrl}\"",
            WorkingDirectory = Path.GetDirectoryName(apiProjectPath)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.Environment["ASPNETCORE_URLS"] = apiUrl;
        return StartProcess(psi);
    }

    static Process StartProcess(ProcessStartInfo psi)
    {
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) Console.WriteLine("[API] " + e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) Console.Error.WriteLine("[API] " + e.Data); };
        if (!p.Start()) throw new InvalidOperationException("Failed to start API process.");
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        return p;
    }

    static void WaitForApi(string url, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (IsPortOpen(url)) return;
            Thread.Sleep(500);
        }
        throw new TimeoutException($"API did not become ready at {url} within {timeout.TotalSeconds} seconds.");
    }

    static bool IsPortOpen(string url)
    {
        try
        {
            var uri = new Uri(url);
            using var client = new TcpClient();
            var task = client.ConnectAsync(uri.Host, uri.Port);
            return task.Wait(TimeSpan.FromMilliseconds(400)) && client.Connected;
        }
        catch { return false; }
    }

    static string? FindApiExe(string baseDir)
    {
        // Packaged layout: Pos.Api.exe next to desktop exe or in ./api/
        var candidates = new[]
        {
            Path.Combine(baseDir, "Pos.Api.exe"),
            Path.Combine(baseDir, "api", "Pos.Api.exe"),
            Path.Combine(baseDir, "..", "Pos.Api", "Pos.Api.exe"),
        };
        foreach (var c in candidates)
        {
            var full = Path.GetFullPath(c);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    static string? FindApiProject(string baseDir)
    {
        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            // Common layouts: sibling project, backend/* layout, or repo-root/backend/* layout.
            var candidates = new[]
            {
                Path.Combine(dir.FullName, "Pos.Api", "Pos.Api.csproj"),
                Path.Combine(dir.FullName, "backend", "Pos.Api", "Pos.Api.csproj"),
                Path.GetFullPath(Path.Combine(dir.FullName, "..", "Pos.Api", "Pos.Api.csproj")),
                Path.GetFullPath(Path.Combine(dir.FullName, "..", "backend", "Pos.Api", "Pos.Api.csproj")),
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }

            dir = dir.Parent;
        }
        return null;
    }

    static void TryStopProcess(Process? p)
    {
        if (p == null) return;
        try
        {
            if (!p.HasExited)
            {
                p.Kill(entireProcessTree: true);
                p.WaitForExit(5000);
            }
        }
        catch { /* best-effort */ }
        finally { p.Dispose(); }
    }
}
