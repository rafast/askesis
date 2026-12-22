using System.Buffers.Binary;
using System.IO.Compression;

namespace Askesis.HealthData.Tests.Garmin;

/// <summary>Writes activity files like the ones of a Garmin watch, with the sets of a strength training.</summary>
internal sealed class FitWriter(bool isBigEndian = false)
{
    private const byte Enum = 0x00;
    private const byte UInt16 = 0x84;
    private const byte UInt32 = 0x86;
    private const ushort Empty = 0xFFFF;

    private readonly List<byte> _data = [];

    /// <summary>A message the reader has to skip: a heart rate record with a field of a custom sensor.</summary>
    public FitWriter Record()
    {
        _data.AddRange([0x61, 0, isBigEndian ? (byte)1 : (byte)0]);
        Add16(20);
        _data.AddRange([1, 3, 1, 0x02, /* developer fields: */ 1, 0, 2, 0]);
        _data.AddRange([0x01, 140, 9, 9]);
        return this;
    }

    public FitWriter Set(
        double seconds, int repetitions, double? weightKg, int category, int? step) =>
        Message(isActive: true, seconds, (ushort)repetitions, weightKg is { } kg ? (ushort)(kg * 16) : Empty, (ushort)category, step);

    public FitWriter Rest(double seconds) => Message(isActive: false, seconds, Empty, Empty, Empty, step: null);

    public byte[] File()
    {
        var header = new byte[14];
        header[0] = 14;
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), _data.Count);
        ".FIT"u8.CopyTo(header.AsSpan(8));

        // The last two bytes are the checksum, which the reader does not use.
        return [.. header, .. _data, 0, 0];
    }

    public byte[] Zip()
    {
        using var body = new MemoryStream();
        using (var archive = new ZipArchive(body, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = archive.CreateEntry("123_ACTIVITY.fit").Open();
            entry.Write(File());
        }

        return body.ToArray();
    }

    private FitWriter Message(bool isActive, double seconds, ushort repetitions, ushort weight, ushort category, int? step)
    {
        // The definition: duration, repetitions, weight, type, a list of two categories, and the planned step.
        _data.AddRange([0x40, 0, isBigEndian ? (byte)1 : (byte)0]);
        Add16(225);
        _data.AddRange([6, 0, 4, UInt32, 3, 2, UInt16, 4, 2, UInt16, 5, 1, Enum, 7, 4, UInt16, 11, 2, UInt16]);

        _data.Add(0x00);
        var duration = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(duration, (uint)(seconds * 1000));
        if (isBigEndian)
        {
            Array.Reverse(duration);
        }

        _data.AddRange(duration);
        Add16(repetitions);
        Add16(weight);
        _data.Add(isActive ? (byte)1 : (byte)0);
        Add16(category);
        Add16(Empty);
        Add16((ushort?)step ?? Empty);
        return this;
    }

    private void Add16(ushort value)
    {
        var (low, high) = ((byte)value, (byte)(value >> 8));
        _data.AddRange(isBigEndian ? [high, low] : [low, high]);
    }
}
