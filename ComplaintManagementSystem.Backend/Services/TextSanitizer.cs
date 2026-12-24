using System.Globalization;
using System.Text;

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

    // Pastikan rentetan mengandungi sekurang-kurangnya satu aksara yang benar-benar kelihatan
    // (elak input yang hanya terdiri daripada ZWJ, ZWNJ, soft hyphen, atau pengisi ruang halimunan).
    public static bool HasVisibleContent(string value)
    {
        foreach (Rune rune in value.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune) || IsInvisibleFillerRune(rune))
            {
                continue;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (category is
                UnicodeCategory.Control or
                UnicodeCategory.Format or
                UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpaceSeparator or
                UnicodeCategory.LineSeparator or
                UnicodeCategory.ParagraphSeparator)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsInvisibleFillerRune(Rune rune)
    {
        return rune.Value is
            0x115F or // Hangul Choseong Filler
            0x1160 or // Hangul Jungseong Filler
            0x2800 or // Braille Pattern Blank
            0x3164 or // Hangul Filler
            0xFFA0;   // Halfwidth Hangul Filler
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

