namespace ComplaintManagementSystem.Backend.Services;

internal static class TextSanitizer
{
    public static bool HasDisallowedCharacters(string value, bool allowMultiline = false)
    {
        foreach (char character in value)
        {
            bool isDisallowedControl = char.IsControl(character) &&
                                       (!allowMultiline || character is not ('\r' or '\n' or '\t'));

            if (isDisallowedControl || IsDangerousFormatCharacter(character))
            {
                return true;
            }
        }

        return false;
    }

    // Sekat hanya aksara BiDi spoofing & zero-width berbahaya sambil membenarkan ZWJ (U+200D), ZWNJ (U+200C), dan soft hyphen (U+00AD).
    private static bool IsDangerousFormatCharacter(char character)
    {
        return character is
            '\u061C' or // Arabic Letter Mark
            '\u200B' or // Zero Width Space
            '\u200E' or // Left-to-Right Mark
            '\u200F' or // Right-to-Left Mark
            '\u2060' or // Word Joiner
            '\uFEFF' or // Byte Order Mark / ZWNBSP
            >= '\u202A' and <= '\u202E' or // BiDi Embedding & Override
            >= '\u2066' and <= '\u2069';   // BiDi Isolate
    }
}

