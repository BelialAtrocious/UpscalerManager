using System.Text;
using Upshift.Core.Models;

namespace Upshift.Core.Detection;

/// <summary>Renderer imports, dynamically loaded API names, and explicit renderer build directories.
/// Does not infer APIs from upscaler/proxy DLLs a mod installed.</summary>
public static class GraphicsApiDetector
{
    private static readonly (string Dll, GraphicsApi Api)[] Libraries =
    {
        ("d3d12.dll", GraphicsApi.D3D12), ("d3d11.dll", GraphicsApi.D3D11),
        ("d3d10.dll", GraphicsApi.D3D10), ("d3d10_1.dll", GraphicsApi.D3D10),
        ("d3d9.dll", GraphicsApi.D3D9), ("vulkan-1.dll", GraphicsApi.Vulkan), ("opengl32.dll", GraphicsApi.OpenGL)
    };

    public static GraphicsApi Detect(string exe, string installDir)
    {
        var dir = Path.GetDirectoryName(exe)!;
        var name = Path.GetFileName(exe);
        var relative = Path.GetRelativePath(installDir, dir);
        // Witcher ships separate renderers; its DX12 renderer can load D3D12 dynamically.
        if (name.Equals("witcher3.exe", StringComparison.OrdinalIgnoreCase))
        {
            if (IsDx12Folder(relative)) return GraphicsApi.D3D12;
            if (relative.Split('\\', '/').Any(p => p.Equals("x64", StringComparison.OrdinalIgnoreCase))) return GraphicsApi.D3D11;
        }
        // Both are supported by RDR2. Static helper imports do not describe the selected renderer.
        if (name.Equals("RDR2.exe", StringComparison.OrdinalIgnoreCase)) return GraphicsApi.D3D12 | GraphicsApi.Vulkan;
        if (name.Equals("Cyberpunk2077.exe", StringComparison.OrdinalIgnoreCase)) return GraphicsApi.D3D12;

        var api = Read(exe);
        var pe = PeReader.TryRead(exe);
        // Read the game's local dependencies, not every DLL in its install tree (which includes mods and tools).
        foreach (var dependency in (pe?.Imports ?? Array.Empty<string>()).Take(64))
        {
            if (dependency.Contains('/') || dependency.Contains('\\') || Libraries.Any(l => l.Dll.Equals(dependency, StringComparison.OrdinalIgnoreCase))
                || dependency.Equals("dxgi.dll", StringComparison.OrdinalIgnoreCase)) continue;
            var local = Path.Combine(dir, dependency);
            if (File.Exists(local)) api |= Read(local);
        }
        var unity = Path.Combine(dir, "UnityPlayer.dll");
        if (File.Exists(unity)) api |= Read(unity);
        if (IsDx12Folder(relative) || Directory.Exists(Path.Combine(dir, "D3D12"))) api |= GraphicsApi.D3D12;
        return api;
    }

    public static bool IsDx12Folder(string relative) => relative.Split('\\', '/').Any(p =>
        p.Equals("dx12", StringComparison.OrdinalIgnoreCase) || p.Equals("d3d12", StringComparison.OrdinalIgnoreCase)
        || p.EndsWith("_dx12", StringComparison.OrdinalIgnoreCase) || p.EndsWith("-dx12", StringComparison.OrdinalIgnoreCase));

    private static GraphicsApi Read(string path)
    {
        var pe = PeReader.TryRead(path);
        if (pe is null) return GraphicsApi.None;
        var result = Libraries.Where(l => pe.Imports.Contains(l.Dll, StringComparer.OrdinalIgnoreCase))
            .Aggregate(GraphicsApi.None, (api, l) => api | l.Api);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            // Streaming keeps large game executables from allocating hundreds of MB. Overlap handles split names.
            var buffer = new byte[128 * 1024];
            var tail = "";
            int count;
            while ((count = stream.Read(buffer)) > 0)
            {
                var text = tail + Encoding.Latin1.GetString(buffer, 0, count);
                foreach (var (dll, api) in Libraries)
                    if (text.Contains(dll, StringComparison.OrdinalIgnoreCase)
                        || text.Contains(string.Join("\0", dll.ToCharArray()) + "\0", StringComparison.OrdinalIgnoreCase)) result |= api;
                tail = text.Length > 32 ? text[^32..] : text;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return result;
    }
}
