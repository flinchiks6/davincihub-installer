using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DavinciHub.Tests;

/// <summary>A davinci bootloader that speaks the fastboot protocol over TCP, so the official fastboot can be tested without a phone.</summary>
public sealed class FakePhone : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private byte[] _downloaded = [];

    public FakePhone()
    {
        _listener.Start();
        _ = AcceptAsync();
    }

    public string Serial => "tcp:127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port;

    public Dictionary<string, string> Variables { get; } = new()
    {
        ["product"] = "davinci", ["unlocked"] = "yes", ["max-download-size"] = "0x100000",
        ["partition-size:boot"] = "0x8000000", ["partition-size:cache"] = "0x18000000", ["partition-size:userdata"] = "0x1A00000000", ["partition-size:dtbo"] = "0x800000"
    };

    /// <summary>Commands that change the phone, for example "erase:dtbo".</summary>
    public List<string> Writes { get; } = [];

    /// <summary>What was written to each partition, with sparse images unpacked.</summary>
    public Dictionary<string, MemoryStream> Partitions { get; } = [];
    public string? FailOn { get; set; }

    /// <summary>A real root filesystem does not fit into memory.</summary>
    public bool DiscardUserdata { get; init; }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                try
                {
                    await ServeAsync(client.GetStream());
                }
                catch (IOException)
                {
                    // fastboot closed the connection.
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        await stream.WriteAsync("FB01"u8.ToArray());
        await ReadAsync(stream, 4);
        while (true)
        {
            var command = Encoding.ASCII.GetString(await MessageAsync(stream));
            if (command.StartsWith("download:"))
            {
                var data = new byte[Convert.ToInt32(command[9..], 16)];
                await SendAsync(stream, $"DATA{data.Length:x8}");
                for (var done = 0; done < data.Length;)
                {
                    var block = await MessageAsync(stream);
                    block.CopyTo(data, done);
                    done += block.Length;
                }
                _downloaded = data;
                await SendAsync(stream, "OKAY");
            }
            else await SendAsync(stream, Answer(command));
        }
    }

    private string Answer(string command)
    {
        if (command.StartsWith("getvar:")) return Variables.TryGetValue(command[7..], out var value) ? "OKAY" + value : "FAILGetVar Variable Not found";
        if (command == "reboot") return "OKAY";
        if (!command.StartsWith("flash:") && !command.StartsWith("erase:")) return "FAILunknown command";
        Writes.Add(command);
        if (command == FailOn) return "FAILwrite failure";
        if (command.StartsWith("flash:")) Store(command[6..]);
        return "OKAY";
    }

    private void Store(string partition)
    {
        if (DiscardUserdata && partition == "userdata") return;
        if (!Partitions.TryGetValue(partition, out var target)) Partitions[partition] = target = new MemoryStream();
        var data = _downloaded.AsSpan();
        if (BinaryPrimitives.ReadUInt32LittleEndian(data) != 0xED26FF3A)
        {
            target.SetLength(0);
            target.Write(data);
            return;
        }

        int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(_downloaded.AsSpan(at));
        int U32(int at) => (int)BinaryPrimitives.ReadUInt32LittleEndian(_downloaded.AsSpan(at));
        var block = U32(12);
        long offset = 0;
        for (int at = U16(8), left = U32(20); left > 0; left--)
        {
            var length = (long)U32(at + 4) * block;
            if (U16(at) == 0xCAC1)
            {
                target.Position = offset;
                target.Write(_downloaded, at + U16(10), (int)length);
            }
            if (U16(at) != 0xCAC4) offset += length;
            at += U32(at + 8);
        }
    }

    private static Task SendAsync(NetworkStream stream, string text)
    {
        var message = new byte[8 + text.Length];
        BinaryPrimitives.WriteInt64BigEndian(message, text.Length);
        Encoding.ASCII.GetBytes(text).CopyTo(message, 8);
        return stream.WriteAsync(message).AsTask();
    }

    private static async Task<byte[]> MessageAsync(NetworkStream stream) =>
        await ReadAsync(stream, (int)BinaryPrimitives.ReadInt64BigEndian(await ReadAsync(stream, 8)));

    private static async Task<byte[]> ReadAsync(NetworkStream stream, int count)
    {
        var buffer = new byte[count];
        await stream.ReadExactlyAsync(buffer);
        return buffer;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }
}
