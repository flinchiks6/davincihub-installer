using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using DavinciHub.App.Services;
using DavinciHub.Core.Archives;
using DavinciHub.Core.Devices;
using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Install;
using DavinciHub.Core.Logging;
using DavinciHub.Core.Processes;
using DavinciHub.Core.Profiles;

// The interface language is global state, so tests run one after another.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace DavinciHub.Tests;

/// <summary>A temporary directory with the services wired to fakes.</summary>
public sealed class Sandbox : IDisposable
{
    public Sandbox()
    {
        Loc.Language = AppLanguage.English;
        Root = Path.Combine(Path.GetTempPath(), "davincihub-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Tools);
        foreach (var tool in new[] { "adb", "fastboot" })
            File.WriteAllText(Path.Combine(Tools, PlatformAdapter.Current.ExecutableName(tool)), "");
        Paths = new AppPaths(Path.Combine(Root, "data"), Path.Combine(Root, "downloads"));
    }

    public string Root { get; }
    public string Tools => Path.Combine(Root, "tools");
    public AppPaths Paths { get; }
    public SessionLog Log { get; } = new();

    public static OsCatalog Catalog { get; } = OsCatalog.Load(OsCatalog.DefaultDirectory);
    public static OsProfile Ubuntu => Catalog.Profiles.Single(p => p.Id == "ubuntu-davinci-gnome");
    public static OsProfile Arch => Catalog.Profiles.Single(p => p.Id == "arch-davinci-kde");

    /// <summary>A profile whose steps are not confirmed yet, as a new system starts out.</summary>
    public static OsProfile Locked => OsCatalog.Parse(File.ReadAllText(Path.Combine(OsCatalog.DefaultDirectory, "arch-davinci-kde", "system.json")), LockedScenario);

    private const string LockedScenario = """
        { "schema": 1, "method": "fastboot-images", "status": "locked", "lockReason": { "ru": "Сценарий не подтверждён.", "en": "The scenario is not confirmed." }, "source": null, "steps": [] }
        """;

    /// <summary>Copies the shipped profiles and locks the Arch one.</summary>
    public string LockedCatalog()
    {
        var target = Path.Combine(Root, "systems");
        foreach (var file in Directory.GetFiles(OsCatalog.DefaultDirectory, "*.json", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(OsCatalog.DefaultDirectory, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
        File.WriteAllText(Path.Combine(target, "arch-davinci-kde", "install.json"), LockedScenario);
        return target;
    }

    public string Zip(Action<Firmware>? change = null, string name = "Ubuntu-Davinci-GNOME-ubuntu-gnome-9.9.9.zip")
    {
        var firmware = new Firmware(arch: name.StartsWith("Arch", StringComparison.Ordinal));
        change?.Invoke(firmware);
        return firmware.Write(Path.Combine(Root, name));
    }

    public Task<VerificationReport> VerifyAsync(string zip, OsProfile? profile = null) =>
        new ArchiveVerifier(Paths.Work).VerifyAsync(zip, profile ?? Ubuntu, [], Log, null, null, CancellationToken.None);

    public FastbootClient Fastboot(IProcessRunner runner, string? tools = null) =>
        new(runner, new PlatformTools(PlatformAdapter.Current, null, tools ?? Tools));

    public InstallEngine Engine(IProcessRunner runner, string? tools = null)
    {
        var fastboot = Fastboot(runner, tools);
        return new InstallEngine(fastboot, new DeviceInspector(fastboot), Paths);
    }

    public AppServices Services(IProcessRunner runner, HttpMessageHandler http, string? systems = null, string language = "en")
    {
        Directory.CreateDirectory(Paths.Data);
        File.WriteAllText(Paths.SettingsFile, $$"""{"Language":"{{language}}"}""");
        return new AppServices(Paths, systems ?? OsCatalog.DefaultDirectory, new HttpClient(http), runner, PlatformAdapter.Current, Tools);
    }

    public void Dispose()
    {
        Log.Dispose();
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
            // Windows may still hold a handle for a moment; the directory is temporary anyway.
        }
    }
}

/// <summary>Builds a small ZIP with the same structure as the official releases.</summary>
public sealed class Firmware
{
    public const int BlockSize = 4096;

    public Firmware(bool arch = false)
    {
        Rootfs = RandomNumberGenerator.GetBytes(BlockSize * 700);
        Encoding.ASCII.GetBytes(arch ? "mi9t-arch-root" : "mi9t-root").CopyTo(Rootfs, 1144);
        Files = new Dictionary<string, byte[]>
        {
            ["uboot.img"] = Image(200_000, "ANDROID!", "xiaomi,davinci"),
            ["esp.img"] = Esp(arch ? "title Arch Linux ARM - Plasma Desktop" : "title Ubuntu"),
            ["rootfs.img"] = Sparse(Rootfs, 100)
        };
    }

    public byte[] Rootfs { get; }
    public Dictionary<string, byte[]> Files { get; }
    public bool WithSums { get; set; } = true;
    public Dictionary<string, string> WrongSums { get; } = [];
    public Action<ZipArchive>? Extra { get; set; }

    public string Write(string path)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, data) in Files) Add(zip, name, data);
        if (WithSums)
        {
            var lines = Files.Select(f => $"{WrongSums.GetValueOrDefault(f.Key, Convert.ToHexStringLower(SHA256.HashData(f.Value)))}  {f.Key}");
            Add(zip, "SHA256SUMS", Encoding.ASCII.GetBytes(string.Join('\n', lines) + "\n"));
        }
        Extra?.Invoke(zip);
        return path;
    }

    public static void Add(ZipArchive zip, string name, byte[] data)
    {
        using var stream = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
        stream.Write(data);
    }

    public static byte[] Image(int size, string magic, string marker)
    {
        var image = RandomNumberGenerator.GetBytes(size);
        Encoding.ASCII.GetBytes(magic).CopyTo(image, 0);
        Encoding.ASCII.GetBytes(marker).CopyTo(image, size / 2);
        return image;
    }

    private static byte[] Esp(string title)
    {
        var image = Image(600_000, "", "xiaomi,davinci");
        "FAT32   "u8.CopyTo(image.AsSpan(82));
        Encoding.ASCII.GetBytes(title).CopyTo(image, 9000);
        (image[510], image[511]) = (0x55, 0xAA);
        return image;
    }

    /// <summary>Android sparse image v1.0: one raw chunk followed by a hole.</summary>
    private static byte[] Sparse(byte[] data, int holeBlocks)
    {
        var blocks = data.Length / BlockSize;
        var image = new byte[28 + 12 + data.Length + 12];
        var span = image.AsSpan();
        void U16(int at, int value) => BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(at), (ushort)value);
        void U32(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(at), value);
        U32(0, 0xED26FF3A); U16(4, 1); U16(6, 0); U16(8, 28); U16(10, 12);
        U32(12, BlockSize); U32(16, (uint)(blocks + holeBlocks)); U32(20, 2); U32(24, 0);
        U16(28, 0xCAC1); U32(32, (uint)blocks); U32(36, (uint)(12 + data.Length));
        data.CopyTo(span[40..]);
        var hole = 40 + data.Length;
        U16(hole, 0xCAC3); U32(hole + 4, (uint)holeBlocks); U32(hole + 8, 12);
        return image;
    }
}

/// <summary>Imitates the text and the exit codes of fastboot 37 with a phone attached.</summary>
public sealed class FakeFastboot : IProcessRunner
{
    public string? Serial { get; set; } = "7a1b2c3d";

    /// <summary>Serial number of a phone that is running Android.</summary>
    public string? Android { get; set; }
    public string Product { get; set; } = "davinci";
    public string Unlocked { get; set; } = "yes";
    public string CacheSize { get; set; } = "0x18000000";
    public TimeSpan Delay { get; set; }

    /// <summary>Every command that changes the phone, in order.</summary>
    public List<string> Writes { get; } = [];

    /// <summary>Replaces the answer to a write command; the key is "flash cache" or "erase dtbo".</summary>
    public Dictionary<string, (int ExitCode, string[] Lines)> Answers { get; } = [];
    public Action<string>? AfterWrite { get; set; }

    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, ProcessOptions? options = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (Path.GetFileNameWithoutExtension(fileName) == "adb" && arguments[0] == "-s")
        {
            if (arguments[1] != Android) return Result(options, 1, $"error: device '{arguments[1]}' not found");
            if (arguments[2] == "shell") return Result(options, 0, "davinci");
            if (arguments[2] != "reboot" || arguments[3] != "bootloader") throw new InvalidOperationException("Unexpected command: " + string.Join(' ', arguments));
            (Serial, Android) = (Android, null);
            return Result(options, 0);
        }
        if (Path.GetFileNameWithoutExtension(fileName) == "adb")
            return arguments[0] == "devices" ? Result(options, 0, Android is null ? ["List of devices attached"] : ["List of devices attached", $"{Android}\tdevice product:davinci model:Mi_9T device:davinci"])
                : Result(options, 0, "Android Debug Bridge version 1.0.41", "Version 37.0.3-14312041");

        if (arguments[0] != "-s")
            return arguments[0] switch
            {
                "--version" => Result(options, 0, "fastboot version 37.0.3-14312041"),
                "help" => Result(options, 0, " devices [-l]", " getvar NAME", " flash PARTITION [FILENAME]", " erase PARTITION...", " reboot [bootloader]"),
                "devices" => Result(options, 0, Serial is null ? [] : [$"{Serial}\t fastboot"]),
                _ => throw new InvalidOperationException("Unexpected command: " + string.Join(' ', arguments))
            };

        if (arguments[1] != Serial) return new ProcessResult(1, [$"< waiting for {arguments[1]} >"], Aborted: true);
        if (arguments[2] == "getvar")
        {
            var name = arguments[3];
            var value = name switch
            {
                "product" => Product,
                "unlocked" => Unlocked,
                "partition-size:boot" => "0x8000000",
                "partition-size:cache" => CacheSize,
                "partition-size:userdata" => "0x1A00000000",
                _ => null
            };
            return Result(options, 0, value is null ? $"getvar:{name} FAILED (remote: 'GetVar Variable Not found')" : $"{name}: {value}", "Finished. Total time: 0.001s");
        }

        var command = $"{arguments[2]} {arguments.ElementAtOrDefault(3)}".Trim();
        Writes.Add(arguments.Count > 4 ? $"{command} {Path.GetFileName(arguments[4])}" : command);
        var (code, lines) = Answers.TryGetValue(command, out var answer) ? answer : (0, Success(arguments));
        foreach (var line in lines)
        {
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, CancellationToken.None);
            options?.OnLine?.Invoke(line);
        }
        AfterWrite?.Invoke(command);
        return new ProcessResult(code, lines);
    }

    private static string[] Success(IReadOnlyList<string> arguments) => arguments[2] switch
    {
        "erase" => [$"Erasing '{arguments[3]}'                                OKAY [  0.012s]", "Finished. Total time: 0.020s"],
        "reboot" => ["Rebooting                                          OKAY [  0.001s]", "Finished. Total time: 0.001s"],
        _ when arguments[3] == "userdata" =>
        [
            "Fetching super                                     FAILED (remote: 'unknown command')",
            "Sending sparse 'userdata' 1/3 (786428 KB)          OKAY [ 18.209s]", "Writing 'userdata'                                 OKAY [  4.104s]",
            "Sending sparse 'userdata' 2/3 (786428 KB)          OKAY [ 18.114s]", "Writing 'userdata'                                 OKAY [  4.027s]",
            "Sending sparse 'userdata' 3/3 (512000 KB)          OKAY [ 12.541s]", "Writing 'userdata'                                 OKAY [  2.871s]",
            "Finished. Total time: 59.866s"
        ],
        _ => [$"Sending '{arguments[3]}' (600 KB)                         OKAY [  0.024s]", $"Writing '{arguments[3]}'                                 OKAY [  0.012s]", "Finished. Total time: 0.051s"]
    };

    private static ProcessResult Result(ProcessOptions? options, int code, params string[] lines)
    {
        foreach (var line in lines) options?.OnLine?.Invoke(line);
        return new ProcessResult(code, lines);
    }
}

/// <summary>Answers HTTP requests from a function and remembers them.</summary>
public sealed class FakeHttp(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(answer(request));
    }

    /// <summary>GitHub with the releases of both systems as they were published.</summary>
    /// <param name="newestVersion">The latest release of this application; without it the page answers 404 like a private repository.</param>
    public static FakeHttp GitHub(string? newestVersion = null) => new(request =>
    {
        var file = request.RequestUri!.AbsolutePath switch
        {
            "/repos/flinchiks6/Ubuntu-Davinci/releases" => "ubuntu-releases.json",
            "/repos/flinchiks6/Arch-Davinci/releases" => "arch-releases.json",
            _ => null
        };
        if (newestVersion is not null && request.RequestUri.AbsolutePath == $"/repos/{AppInfo.Repository}/releases/latest")
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{"tag_name":"v{{newestVersion}}","html_url":"https://github.com/{{AppInfo.Repository}}/releases/tag/v{{newestVersion}}"}""")
            };
        return file is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("""{"message":"Not Found"}""") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file))) };
    });
}

public sealed class Observer : IInstallObserver
{
    public List<StageUpdate> Stages { get; } = [];
    public List<double> Fractions { get; } = [];
    public bool Committed { get; private set; }
    public Action<StageUpdate>? Stage { get; init; }

    public void OnStage(StageUpdate update)
    {
        Stages.Add(update);
        Stage?.Invoke(update);
    }

    public void OnProgress(double fraction, string? activity) => Fractions.Add(fraction);
    public void OnPointOfNoReturn() => Committed = true;
}
