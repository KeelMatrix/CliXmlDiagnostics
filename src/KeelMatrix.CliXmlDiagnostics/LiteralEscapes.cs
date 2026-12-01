using System.Text;
using System.Threading;

namespace KeelMatrix.CliXmlDiagnostics;

internal static class LiteralEscapes
{
    internal static string? Decode(string literal, CancellationToken cancellation)
    {
        StringBuilder? result = null;
        bool needsLow = false;
        int nextPoll = 0;
        for (int i = 0; i < literal.Length;)
        {
            if (i >= nextPoll)
            {
                cancellation.ThrowIfCancellationRequested();
                nextPoll = i + 512;
            }
            char value = literal[i];
            int width = 1;
            if (value == '_' && TryReadEscape(literal, i, out char unit))
            {
                result ??= new StringBuilder(literal.Length).Append(literal, 0, i);
                value = unit;
                width = 7;
            }
            if (char.IsLowSurrogate(value) != needsLow) return null;
            needsLow = char.IsHighSurrogate(value);
            result?.Append(value);
            i += width;
        }
        return needsLow ? null : result?.ToString() ?? literal;
    }

    private static bool TryReadEscape(string text, int start, out char unit)
    {
        unit = default;
        if (text.Length - start < 7 || text[start + 1] != 'x' || text[start + 6] != '_') return false;
        int value = 0;
        for (int i = start + 2; i < start + 6; i++)
        {
            int digit = text[i] switch
            {
                >= '0' and <= '9' => text[i] - '0',
                >= 'A' and <= 'F' => text[i] - 'A' + 10,
                >= 'a' and <= 'f' => text[i] - 'a' + 10,
                _ => -1
            };
            if (digit < 0) return false;
            value = (value << 4) | digit;
        }
        unit = (char)value;
        return true;
    }
}
