using System.Buffers.Binary;
using System.Text;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Core.Archives;

/// <summary>Recognises the image format and searches for device markers while the image is streamed once.</summary>
public sealed class ImageInspector
{
    private const int HeadSize = 4096;
    private const uint SparseMagic = 0xED26FF3A;

    private readonly byte[] _head = new byte[HeadSize];
    private readonly byte[][] _markers;
    private readonly bool[] _found;
    private readonly int _overlap;
    private byte[] _window = [];
    private int _tail;
    private int _headLength;
    private long _length;

    public ImageInspector(IEnumerable<string> markers)
    {
        _markers = markers.Select(Encoding.ASCII.GetBytes).ToArray();
        _found = new bool[_markers.Length];
        _overlap = _markers.Length == 0 ? 0 : _markers.Max(m => m.Length) - 1;
    }

    public void Append(ReadOnlySpan<byte> data)
    {
        if (_headLength < HeadSize)
        {
            var take = Math.Min(HeadSize - _headLength, data.Length);
            data[..take].CopyTo(_head.AsSpan(_headLength));
            _headLength += take;
        }
        _length += data.Length;

        if (_found.All(f => f)) return;

        // Keep the end of the previous block so that a marker split between two reads is still found.
        if (_window.Length < _tail + data.Length) Array.Resize(ref _window, _overlap + data.Length);
        data.CopyTo(_window.AsSpan(_tail));
        var window = _window.AsSpan(0, _tail + data.Length);
        for (var i = 0; i < _markers.Length; i++)
            if (!_found[i]) _found[i] = window.IndexOf(_markers[i]) >= 0;

        _tail = Math.Min(_overlap, window.Length);
        window[^_tail..].CopyTo(_window);
    }

    public bool Contains(string marker)
    {
        var bytes = Encoding.ASCII.GetBytes(marker);
        for (var i = 0; i < _markers.Length; i++)
            if (_markers[i].AsSpan().SequenceEqual(bytes)) return _found[i];
        return false;
    }

    public ImageFormat? Format
    {
        get
        {
            var head = _head.AsSpan(0, _headLength);
            if (head.StartsWith("ANDROID!"u8)) return ImageFormat.AndroidBoot;
            if (head.Length >= 28 && BinaryPrimitives.ReadUInt32LittleEndian(head) == SparseMagic) return ImageFormat.AndroidSparse;
            if (head.Length >= 512 && head[510] == 0x55 && head[511] == 0xAA && head.Slice(82, 5).SequenceEqual("FAT32"u8)) return ImageFormat.Fat32;
            if (head.Length >= 1082 && head[1080] == 0x53 && head[1081] == 0xEF) return ImageFormat.Ext4;
            return null;
        }
    }

    /// <summary>Bytes the image occupies on the partition: sparse images expand, others are written as they are.</summary>
    public long ExpandedSize
    {
        get
        {
            if (Format != ImageFormat.AndroidSparse) return _length;
            long blockSize = BinaryPrimitives.ReadUInt32LittleEndian(_head.AsSpan(12));
            long blocks = BinaryPrimitives.ReadUInt32LittleEndian(_head.AsSpan(16));
            return blockSize * blocks;
        }
    }
}
