using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ApkToUnity.Services;

public sealed record AssetRipperExportResult(
    string UnityProjectDirectory,
    string PrimaryAssetsDirectory,
    int ObjCount,
    int PngCount,
    int WavCount,
    int OtherAudioCount);

public static class AssetRipperExporter
{
    public static async Task<AssetRipperExportResult> ExportAsync(
        string executablePath,
        string extractedApkDirectory,
        string outputDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("AssetRipper executable not found.", executablePath);
        if (!Directory.Exists(extractedApkDirectory))
            throw new DirectoryNotFoundException(extractedApkDirectory);

        var unityOutput = Path.Combine(outputDirectory, "UnityProject");
        var primaryOutput = Path.Combine(outputDirectory, "PrimaryAssets");
        EnsureNewDirectory(unityOutput);
        EnsureNewDirectory(primaryOutput);

        using var portReservation = new TcpListener(IPAddress.Loopback, 0);
        portReservation.Start();
        int port = ((IPEndPoint)portReservation.LocalEndpoint).Port;
        portReservation.Stop();

        var start = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("--headless");
        start.ArgumentList.Add("--port");
        start.ArgumentList.Add(port.ToString());

        using var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        var outputLog = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (outputLog) outputLog.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (outputLog) outputLog.AppendLine(e.Data); };

        progress?.Report("Starting AssetRipper engine…");
        if (!process.Start()) throw new InvalidOperationException("Could not start AssetRipper.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { BaseAddress = new Uri($"http://127.0.0.1:{port}/"), Timeout = TimeSpan.FromMinutes(45) };
            await WaitForServerAsync(client, process, outputLog, cancellationToken);

            progress?.Report("Loading extracted Unity files into AssetRipper…");
            await PostPathAsync(client, "LoadFolder", extractedApkDirectory, cancellationToken);

            progress?.Report("Exporting editable Unity project (scenes, prefabs, scripts, textures, audio, and materials)…");
            await PostPathAsync(client, "Export/UnityProject", unityOutput, cancellationToken);

            progress?.Report("Exporting portable primary assets…");
            await PostPathAsync(client, "Export/PrimaryContent", primaryOutput, cancellationToken);

            progress?.Report("Converting exported GLB meshes to OBJ…");
            int objCount = GlbObjConverter.ConvertDirectory(primaryOutput, cancellationToken);

            int pngCount = Directory.Exists(primaryOutput)
                ? Directory.EnumerateFiles(primaryOutput, "*.png", SearchOption.AllDirectories).Count() : 0;
            int wavCount = Directory.Exists(primaryOutput)
                ? Directory.EnumerateFiles(primaryOutput, "*.wav", SearchOption.AllDirectories).Count() : 0;
            int otherAudioCount = Directory.Exists(primaryOutput)
                ? Directory.EnumerateFiles(primaryOutput, "*", SearchOption.AllDirectories)
                    .Count(f => new[] { ".ogg", ".mp3", ".aiff", ".aif" }.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)) : 0;

            var exportedProject = Directory.Exists(Path.Combine(unityOutput, "ExportedProject"))
                ? Path.Combine(unityOutput, "ExportedProject")
                : unityOutput;

            if (!Directory.Exists(exportedProject) || !Directory.EnumerateFileSystemEntries(exportedProject).Any())
                throw new InvalidDataException("AssetRipper did not produce an editable Unity project. Check the engine log and source APK.");
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "asset-export-summary.txt"),
                $"Unity project: {exportedProject}{Environment.NewLine}" +
                $"Primary assets: {primaryOutput}{Environment.NewLine}" +
                $"OBJ models converted: {objCount}{Environment.NewLine}" +
                $"PNG textures: {pngCount}{Environment.NewLine}" +
                $"WAV audio: {wavCount}{Environment.NewLine}" +
                $"Other audio: {otherAudioCount}{Environment.NewLine}" +
                "Scenes and prefabs are included when recoverable in the Unity project export." + Environment.NewLine,
                cancellationToken);

            return new AssetRipperExportResult(exportedProject, primaryOutput, objCount, pngCount, wavCount, otherAudioCount);
        }
        finally
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        }
    }

    private static void EnsureNewDirectory(string path)
    {
        if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
            throw new IOException($"Refusing to overwrite non-empty export folder: {path}");
        Directory.CreateDirectory(path);
    }

    private static async Task WaitForServerAsync(HttpClient client, Process process, StringBuilder log, CancellationToken token)
    {
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            token.ThrowIfCancellationRequested();
            if (process.HasExited)
                throw new InvalidOperationException("AssetRipper exited before its local API started. " + ReadLog(log));
            try
            {
                using var response = await client.GetAsync("", token);
                if ((int)response.StatusCode < 500) return;
            }
            catch (HttpRequestException) { }
            await Task.Delay(750, token);
        }
        throw new TimeoutException("AssetRipper's local API did not start within two minutes. " + ReadLog(log));
    }

    private static async Task PostPathAsync(HttpClient client, string endpoint, string path, CancellationToken token)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["Path"] = path });
        using var response = await client.PostAsync(endpoint, content, token);
        if (!response.IsSuccessStatusCode && (int)response.StatusCode is not (>= 300 and < 400))
        {
            var body = await response.Content.ReadAsStringAsync(token);
            throw new InvalidOperationException($"AssetRipper request '{endpoint}' failed ({(int)response.StatusCode}): {body}");
        }
    }

    private static string ReadLog(StringBuilder log)
    {
        lock (log) return log.Length == 0 ? "No engine log was received." : log.ToString();
    }
}

internal static class GlbObjConverter
{
    public static int ConvertDirectory(string root, CancellationToken token)
    {
        if (!Directory.Exists(root)) return 0;
        int converted = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*.glb", SearchOption.AllDirectories))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var obj = Path.ChangeExtension(file, ".obj");
                if (File.Exists(obj)) continue;
                if (ConvertOne(file, obj)) converted++;
            }
            catch (InvalidDataException) { }
        }
        return converted;
    }

    private static bool ConvertOne(string glbPath, string objPath)
    {
        var bytes = File.ReadAllBytes(glbPath);
        if (bytes.Length < 20 || BitConverter.ToUInt32(bytes, 0) != 0x46546C67 || BitConverter.ToUInt32(bytes, 4) != 2)
            throw new InvalidDataException("Invalid GLB header.");

        int offset = 12;
        JsonDocument? document = null;
        byte[]? binary = null;
        while (offset + 8 <= bytes.Length)
        {
            uint length = BitConverter.ToUInt32(bytes, offset);
            uint type = BitConverter.ToUInt32(bytes, offset + 4);
            offset += 8;
            if (length > bytes.Length - offset) throw new InvalidDataException("Invalid GLB chunk length.");
            if (type == 0x4E4F534A)
                document = JsonDocument.Parse(bytes.AsMemory(offset, (int)length));
            else if (type == 0x004E4942)
                binary = bytes.AsSpan(offset, (int)length).ToArray();
            offset += (int)length;
        }
        if (document is null || binary is null) throw new InvalidDataException("GLB must contain JSON and binary chunks.");

        using (document)
        using (var writer = new StreamWriter(objPath, false, new UTF8Encoding(false)))
        {
            var root = document.RootElement;
            var views = root.GetProperty("bufferViews");
            var accessors = root.GetProperty("accessors");
            var meshes = root.GetProperty("meshes");
            int vertexBase = 1, uvBase = 1, normalBase = 1;
            int meshNumber = 0;

            foreach (var mesh in meshes.EnumerateArray())
            {
                meshNumber++;
                var meshName = mesh.TryGetProperty("name", out var name) ? SafeName(name.GetString() ?? $"Mesh_{meshNumber}") : $"Mesh_{meshNumber}";
                foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
                {
                    if (!primitive.TryGetProperty("attributes", out var attributes) ||
                        !attributes.TryGetProperty("POSITION", out var positionAccessor))
                        continue;

                    var positions = ReadVector3(positionAccessor.GetInt32(), accessors, views, binary);
                    if (positions.Count == 0) continue;
                    var normals = attributes.TryGetProperty("NORMAL", out var normalAccessor)
                        ? ReadVector3(normalAccessor.GetInt32(), accessors, views, binary) : new List<float[]>();
                    var uvs = attributes.TryGetProperty("TEXCOORD_0", out var uvAccessor)
                        ? ReadVector2(uvAccessor.GetInt32(), accessors, views, binary) : new List<float[]>();

                    List<uint> indices;
                    if (primitive.TryGetProperty("indices", out var indexAccessor))
                        indices = ReadIndices(indexAccessor.GetInt32(), accessors, views, binary);
                    else
                        indices = Enumerable.Range(0, positions.Count).Select(i => (uint)i).ToList();

                    int mode = primitive.TryGetProperty("mode", out var modeElement) ? modeElement.GetInt32() : 4;
                    var triangles = Triangulate(indices, mode);
                    if (triangles.Count == 0) continue;

                    writer.WriteLine($"o {meshName}");
                    foreach (var p in positions) writer.WriteLine(FormattableString.Invariant($"v {p[0]} {p[1]} {p[2]}"));
                    foreach (var uv in uvs) writer.WriteLine(FormattableString.Invariant($"vt {uv[0]} {1f - uv[1]}"));
                    foreach (var n in normals) writer.WriteLine(FormattableString.Invariant($"vn {n[0]} {n[1]} {n[2]}"));

                    foreach (var tri in triangles)
                    {
                        writer.Write("f");
                        foreach (var idx in tri)
                        {
                            if (idx >= positions.Count) throw new InvalidDataException("GLB mesh index is out of range.");
                            int v = vertexBase + (int)idx;
                            bool hasUv = idx < uvs.Count;
                            bool hasNormal = idx < normals.Count;
                            if (hasUv && hasNormal) writer.Write($" {v}/{uvBase + (int)idx}/{normalBase + (int)idx}");
                            else if (hasUv) writer.Write($" {v}/{uvBase + (int)idx}");
                            else if (hasNormal) writer.Write($" {v}//{normalBase + (int)idx}");
                            else writer.Write($" {v}");
                        }
                        writer.WriteLine();
                    }
                    vertexBase += positions.Count;
                    uvBase += uvs.Count;
                    normalBase += normals.Count;
                }
            }
        }
        return new FileInfo(objPath).Length > 0;
    }

    private static List<float[]> ReadVector3(int accessorIndex, JsonElement accessors, JsonElement views, byte[] bin) =>
        ReadFloatVectors(accessorIndex, 3, accessors, views, bin);

    private static List<float[]> ReadVector2(int accessorIndex, JsonElement accessors, JsonElement views, byte[] bin) =>
        ReadFloatVectors(accessorIndex, 2, accessors, views, bin);

    private static List<float[]> ReadFloatVectors(int accessorIndex, int components, JsonElement accessors, JsonElement views, byte[] bin)
    {
        var accessor = accessors[accessorIndex];
        if (accessor.GetProperty("componentType").GetInt32() != 5126)
            throw new InvalidDataException("Only float GLB vertex attributes are supported by the OBJ converter.");
        var view = views[accessor.GetProperty("bufferView").GetInt32()];
        int start = view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0;
        start += accessor.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        int stride = view.TryGetProperty("byteStride", out var st) ? st.GetInt32() : components * 4;
        int count = accessor.GetProperty("count").GetInt32();
        if (count < 0 || count > 20_000_000) throw new InvalidDataException("GLB accessor count is invalid.");
        var result = new List<float[]>(count);
        for (int i = 0; i < count; i++)
        {
            int at = checked(start + i * stride);
            if (at < 0 || at + components * 4 > bin.Length) throw new InvalidDataException("GLB vertex buffer is out of range.");
            var vector = new float[components];
            for (int c = 0; c < components; c++) vector[c] = BitConverter.ToSingle(bin, at + c * 4);
            result.Add(vector);
        }
        return result;
    }

    private static List<uint> ReadIndices(int accessorIndex, JsonElement accessors, JsonElement views, byte[] bin)
    {
        var accessor = accessors[accessorIndex];
        int component = accessor.GetProperty("componentType").GetInt32();
        var view = views[accessor.GetProperty("bufferView").GetInt32()];
        int start = (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) +
                    (accessor.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        int count = accessor.GetProperty("count").GetInt32();
        int size = component switch { 5121 => 1, 5123 => 2, 5125 => 4, _ => throw new InvalidDataException("Unsupported GLB index format.") };
        if (count < 0 || count > 60_000_000 || start < 0 || (long)start + (long)count * size > bin.Length)
            throw new InvalidDataException("GLB index buffer is out of range.");
        var indices = new List<uint>(count);
        for (int i = 0; i < count; i++)
        {
            int at = start + i * size;
            indices.Add(component switch
            {
                5121 => bin[at],
                5123 => BitConverter.ToUInt16(bin, at),
                _ => BitConverter.ToUInt32(bin, at)
            });
        }
        return indices;
    }

    private static List<uint[]> Triangulate(List<uint> indices, int mode)
    {
        var result = new List<uint[]>();
        if (mode == 4)
        {
            for (int i = 0; i + 2 < indices.Count; i += 3) result.Add(new[] { indices[i], indices[i + 1], indices[i + 2] });
        }
        else if (mode == 5)
        {
            for (int i = 0; i + 2 < indices.Count; i++)
                result.Add(i % 2 == 0 ? new[] { indices[i], indices[i + 1], indices[i + 2] } : new[] { indices[i + 1], indices[i], indices[i + 2] });
        }
        else if (mode == 6)
        {
            for (int i = 1; i + 1 < indices.Count; i++) result.Add(new[] { indices[0], indices[i], indices[i + 1] });
        }
        return result;
    }

    private static string SafeName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "Mesh" : name.Replace(' ', '_');
    }
}