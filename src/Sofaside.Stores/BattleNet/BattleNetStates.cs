using System.Text;

namespace Sofaside.Stores.BattleNet;

/// <summary>
/// Reads which games Battle.net itself calls out of date. Its file is a protocol buffer without a published
/// description; the few fields used here are the ones other launchers rely on too.
/// </summary>
internal static class BattleNetStates
{
    private const int Install = 1;
    private const int Code = 1;
    private const int State = 4;
    private const int BaseState = 1;
    private const int Installed = 1;
    private const int UpdateComplete = 3;

    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Battle.net",
        "Agent",
        "product.db");

    /// <returns>The uninstall codes of the games that are installed but not up to date.</returns>
    /// <exception cref="InvalidDataException">The file has another form than expected.</exception>
    public static IReadOnlyList<string> FindOutdated(ReadOnlyMemory<byte> file)
    {
        var outdated = new List<string>();
        foreach (var install in Fields(file).Where(field => field.Number == Install))
        {
            var parts = Fields(install.Content).ToList();
            var state = parts.Where(part => part.Number == State)
                .SelectMany(part => Fields(part.Content))
                .Where(part => part.Number == BaseState)
                .SelectMany(part => Fields(part.Content))
                .ToList();
            var code = parts.FirstOrDefault(part => part.Number == Code).Content;
            if (code.Length > 0 && Says(state, Installed, 1) && Says(state, UpdateComplete, 0))
            {
                outdated.Add(Encoding.UTF8.GetString(code.Span));
            }
        }

        return outdated;
    }

    /// <summary>False when the field isn't there: then Battle.net doesn't say.</summary>
    private static bool Says(IEnumerable<Field> state, int number, ulong value) =>
        state.Any(field => field.Number == number && field.Content.IsEmpty && field.Value == value);

    private static IEnumerable<Field> Fields(ReadOnlyMemory<byte> message)
    {
        var place = 0;
        while (place < message.Length)
        {
            var tag = ReadNumber(message.Span, ref place);
            var number = (int)(tag >> 3);
            switch (tag & 7)
            {
                case 0:
                    yield return new Field(number, ReadNumber(message.Span, ref place), default);
                    break;
                case 1:
                    place += sizeof(ulong);
                    break;
                case 2:
                    var length = ReadNumber(message.Span, ref place);
                    if (length > (ulong)(message.Length - place))
                    {
                        throw new InvalidDataException("A field is longer than the file.");
                    }

                    yield return new Field(number, 0, message.Slice(place, (int)length));
                    place += (int)length;
                    break;
                case 5:
                    place += sizeof(uint);
                    break;
                default:
                    throw new InvalidDataException("This isn't a protocol buffer.");
            }
        }
    }

    private static ulong ReadNumber(ReadOnlySpan<byte> message, ref int place)
    {
        ulong number = 0;
        for (var shift = 0; shift < 64 && place < message.Length; shift += 7)
        {
            var part = message[place++];
            number |= (ulong)(part & 0x7F) << shift;
            if (part < 0x80)
            {
                return number;
            }
        }

        throw new InvalidDataException("A number has no end.");
    }

    private readonly record struct Field(int Number, ulong Value, ReadOnlyMemory<byte> Content);
}
