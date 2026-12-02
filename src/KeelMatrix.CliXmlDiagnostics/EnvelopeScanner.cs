using System;
using System.Threading;

namespace KeelMatrix.CliXmlDiagnostics;

// Finds a lexical boundary only. XmlReader validates every complete slice before projection.
internal sealed class EnvelopeScanner
{
    private const string Marker = "#< CLIXML";
    private readonly string input;
    private readonly CancellationToken cancellation;
    private int position;

    internal EnvelopeScanner(string input, CancellationToken cancellation)
    {
        this.input = input;
        this.cancellation = cancellation;
    }

    internal int Position => position;

    internal int FindMarker()
    {
        int boundary = position;
        while (position < input.Length)
        {
            if (input[position] == '#' &&
                (position == boundary || (position == 1 && input[0] == '\uFEFF') ||
                 IsNewline(input[position - 1])) &&
                Matches(Marker))
            {
                int end = position + Marker.Length;
                if (end == input.Length || IsNewline(input[end]))
                {
                    int marker = position;
                    position = end;
                    if (position < input.Length && input[position] == '\r') position++;
                    if (position < input.Length && input[position] == '\n') position++;
                    return marker;
                }
            }
            Advance();
        }
        return input.Length;
    }

    internal CliXmlDiagnosticCode FindRootEnd(int depthLimit)
    {
        int depth = 0;
        while (position < input.Length)
        {
            cancellation.ThrowIfCancellationRequested();
            if (input[position] != '<')
            {
                if (depth == 0 && input[position] is not (' ' or '\t' or '\r' or '\n'))
                    return CliXmlDiagnosticCode.IncompleteEnvelope;
                Advance();
                continue;
            }

            if (SkipDelimited("<!--", "-->") || SkipDelimited("<![CDATA[", "]]>") ||
                SkipDelimited("<?", "?>"))
                continue;

            if (Matches("<!"))
            {
                position += 2;
                SkipTagEnd(declaration: true);
                continue;
            }

            bool closing = Matches("</");
            Advance();
            if (!SkipTagEnd(declaration: false))
                break;

            if (closing)
            {
                if (depth == 0) return CliXmlDiagnosticCode.IncompleteEnvelope;
                depth--;
            }
            else
            {
                if (depth == depthLimit) return CliXmlDiagnosticCode.DepthLimit;
                if (input[position - 2] != '/') depth++;
            }
            if (depth == 0) return CliXmlDiagnosticCode.None;
        }
        return CliXmlDiagnosticCode.IncompleteEnvelope;
    }

    private bool SkipTagEnd(bool declaration)
    {
        char quote = '\0';
        int brackets = 0;
        while (position < input.Length)
        {
            if (declaration && quote == '\0' && input[position] == '<' &&
                (SkipDelimited("<!--", "-->") || SkipDelimited("<?", "?>")))
                continue;

            char current = input[position];
            // A literal '<' interrupts an ordinary tag, even inside an unfinished attribute.
            if (!declaration && current == '<') return false;
            Advance();
            if (quote != '\0')
            {
                if (current == quote) quote = '\0';
            }
            else if (current is '"' or '\'') quote = current;
            else if (declaration && current == '[') brackets++;
            else if (declaration && current == ']' && brackets > 0) brackets--;
            else if (current == '>' && brackets == 0) return true;
        }
        return false;
    }

    private bool SkipDelimited(string start, string end)
    {
        if (!Matches(start)) return false;
        position += start.Length;
        while (position < input.Length && !Matches(end)) Advance();
        if (position < input.Length) position += end.Length;
        return true;
    }

    private bool Matches(string value) =>
        position <= input.Length - value.Length &&
        string.CompareOrdinal(input, position, value, 0, value.Length) == 0;

    private int untilPoll;
    private void Advance()
    {
        if (--untilPoll <= 0)
        {
            cancellation.ThrowIfCancellationRequested();
            untilPoll = 512;
        }
        position++;
    }

    private static bool IsNewline(char value) => value is '\r' or '\n';
}
