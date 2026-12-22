using System.Buffers.Binary;
using System.IO.Compression;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>A set in an activity file: an exercise, or the rest between two of them.</summary>
internal sealed record FitSet(
    bool IsActive, TimeSpan Duration, int? Repetitions, double? WeightKg, int? ExerciseCategory, int? PlannedStep);

/// <summary>
/// Reads the sets of a strength training from a FIT file, the only place where Garmin has them one by one.
/// The numbers of the message and of its fields are in the profile of the FIT SDK.
/// </summary>
internal static class FitFile
{
    private const int SetMessage = 225;

    /// <summary>The sets in the order they were done, or null when the file cannot be read.</summary>
    /// <param name="body">A FIT file, or a zip with one.</param>
    public static IReadOnlyList<FitSet>? ReadSets(byte[] body)
    {
        try
        {
            var file = Unzip(body);
            return file.Length >= 14 && file.AsSpan(8, 4).SequenceEqual(".FIT"u8) ? ReadMessages(file) : null;
        }
        catch (Exception exception) when (exception
            is InvalidDataException or IndexOutOfRangeException or ArgumentOutOfRangeException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static byte[] Unzip(byte[] body)
    {
        if (body is not [(byte)'P', (byte)'K', ..])
        {
            return body;
        }

        using var archive = new ZipArchive(new MemoryStream(body));
        var entry = archive.Entries.FirstOrDefault(
            entry => entry.Name.EndsWith(".fit", StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return [];
        }

        using var content = entry.Open();
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }

    private static List<FitSet> ReadMessages(byte[] file)
    {
        var sets = new List<FitSet>();
        var definitions = new Dictionary<int, Definition>();
        var position = (int)file[0];
        var end = position + BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4));

        while (position < end)
        {
            var header = file[position++];
            var hasShortTime = (header & 0x80) != 0;
            if (!hasShortTime && (header & 0x40) != 0)
            {
                definitions[header & 0x0F] = ReadDefinition(file, ref position, hasDeveloperFields: (header & 0x20) != 0);
                continue;
            }

            var definition = definitions[hasShortTime ? (header >> 5) & 0x03 : header & 0x0F];
            var values = new Dictionary<int, long>();
            foreach (var (number, size, type) in definition.Fields)
            {
                if (ReadValue(file.AsSpan(position, size), type, definition.IsBigEndian) is { } value)
                {
                    values[number] = value;
                }

                position += size;
            }

            position += definition.DeveloperBytes;
            if (definition.Message == SetMessage)
            {
                sets.Add(ToSet(values));
            }
        }

        return sets;
    }

    private static FitSet ToSet(Dictionary<int, long> values)
    {
        int? Integer(int field) => values.TryGetValue(field, out var value) ? (int)value : null;

        return new FitSet(
            IsActive: Integer(5) == 1,
            Duration: TimeSpan.FromMilliseconds(values.GetValueOrDefault(0)),
            Repetitions: Integer(3),
            // In sixteenths of a kilogram. A zero is an exercise without weight.
            WeightKg: Integer(4) is > 0 and var weight ? weight / 16.0 : null,
            ExerciseCategory: Integer(7),
            // The highest bits are flags.
            PlannedStep: Integer(11) & 0x0FFF);
    }

    private static Definition ReadDefinition(byte[] file, ref int position, bool hasDeveloperFields)
    {
        var isBigEndian = file[position + 1] == 1;
        var message = file.AsSpan(position + 2, 2);
        var fields = new (int Number, int Size, int Type)[file[position + 4]];
        position += 5;
        for (var i = 0; i < fields.Length; i++, position += 3)
        {
            fields[i] = (file[position], file[position + 1], file[position + 2] & 0x1F);
        }

        var developerBytes = 0;
        if (hasDeveloperFields)
        {
            var count = file[position++];
            for (var i = 0; i < count; i++, position += 3)
            {
                developerBytes += file[position + 1];
            }
        }

        return new Definition(
            isBigEndian ? BinaryPrimitives.ReadUInt16BigEndian(message) : BinaryPrimitives.ReadUInt16LittleEndian(message),
            isBigEndian,
            fields,
            developerBytes);
    }

    /// <summary>
    /// The first integer of a field. Null when it is empty, which FIT marks with the highest value of the type, or when
    /// it is not an integer.
    /// </summary>
    private static long? ReadValue(ReadOnlySpan<byte> bytes, int type, bool isBigEndian)
    {
        var (size, empty) = type switch
        {
            0 or 2 => (1, 0xFFL),
            1 => (1, 0x7FL),
            3 => (2, 0x7FFFL),
            4 => (2, 0xFFFFL),
            5 => (4, 0x7FFFFFFFL),
            6 => (4, 0xFFFFFFFFL),
            10 => (1, 0L),
            11 => (2, 0L),
            12 => (4, 0L),
            _ => (0, 0L),
        };
        if (size == 0 || bytes.Length < size)
        {
            return null;
        }

        long value = 0;
        for (var i = 0; i < size; i++)
        {
            value = (value << 8) | bytes[isBigEndian ? i : size - 1 - i];
        }

        return value == empty ? null : value;
    }

    private sealed record Definition(
        int Message, bool IsBigEndian, (int Number, int Size, int Type)[] Fields, int DeveloperBytes);
}
