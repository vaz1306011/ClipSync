using System.Text;
using System.Windows.Forms;

namespace ClipSync.WindowsApp.Server;

/// <summary>
/// Extracts plain text from RTF bytes. iOS hands text copied from Notes to the
/// shortcut as an .rtf item; the rich-text control is only used as an RTF
/// parser, on a dedicated STA thread because it needs one.
/// </summary>
internal static class RtfConverter
{
    public static bool IsRtfExtension(string extension) =>
        extension.Equals("rtf", StringComparison.OrdinalIgnoreCase);

    public static string? TryConvertToText(byte[] rtfBytes)
    {
        var rtf = Encoding.Latin1.GetString(rtfBytes);

        if (!rtf.TrimStart().StartsWith("{\\rtf", StringComparison.Ordinal))
        {
            return null;
        }

        // A link is a field: {\field{\*\fldinst HYPERLINK "url"}{\fldrslt text}}.
        // The rich-text control puts the instruction into Text as well, so the
        // pasted text read 'HYPERLINK "url"text'; keep only the shown text.
        rtf = RemoveFieldInstructions(rtf);

        string? text = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var box = new RichTextBox();
                box.Rtf = rtf;
                text = box.Text;
            }
            catch
            {
                text = null;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        return string.IsNullOrEmpty(text) ? null : text.TrimEnd('\r', '\n', '\0');
    }

    /// <summary>Drops every {\*\fldinst ...} (or {\fldinst ...}) group, braces and all.</summary>
    internal static string RemoveFieldInstructions(string rtf)
    {
        var result = new StringBuilder(rtf.Length);
        var index = 0;

        while (true)
        {
            var found = FindFieldInstruction(rtf, index);
            if (found < 0)
            {
                result.Append(rtf, index, rtf.Length - index);
                return result.ToString();
            }

            var end = FindGroupEnd(rtf, found);
            if (end < 0)
            {
                // Unbalanced: leave the rest alone rather than drop text.
                result.Append(rtf, index, rtf.Length - index);
                return result.ToString();
            }

            result.Append(rtf, index, found - index);
            index = end + 1;
        }
    }

    // The '{' that opens a group starting with \*\fldinst or \fldinst.
    private static int FindFieldInstruction(string rtf, int from)
    {
        for (var i = rtf.IndexOf('{', from); i >= 0; i = rtf.IndexOf('{', i + 1))
        {
            if (IsEscaped(rtf, i))
                continue;

            var rest = rtf.AsSpan(i + 1).TrimStart();
            if (rest.StartsWith("\\*"))
                rest = rest[2..].TrimStart();
            if (rest.StartsWith("\\fldinst"))
                return i;
        }

        return -1;
    }

    private static int FindGroupEnd(string rtf, int start)
    {
        var depth = 0;
        for (var i = start; i < rtf.Length; i++)
        {
            if (rtf[i] == '\\')
            {
                i++; // skip the escaped or control character
                continue;
            }

            if (rtf[i] == '{')
                depth++;
            else if (rtf[i] == '}' && --depth == 0)
                return i;
        }

        return -1;
    }

    // A brace preceded by an odd number of backslashes is literal text.
    private static bool IsEscaped(string rtf, int index)
    {
        var count = 0;
        for (var i = index - 1; i >= 0 && rtf[i] == '\\'; i--)
            count++;
        return count % 2 == 1;
    }
}
