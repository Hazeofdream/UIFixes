using System.Text.RegularExpressions;

namespace UIFixes;

// Has nothing from the game in it, so the unit tests can run it without the game
public static class StatText
{
    public static string RemoveTrailingZeros(string input)
    {
        // This matches: a number (so it doesn't apply to periods in words), named "integer"
        // Followed by either
        // a) a dot, some digits, and then a non-zero digit (named "significantDigits"), which is followed by one or more trailing 0
        // b) a dot and some trailing 0
        // And all that is replaced to the original integer, and the significantDigits (if they exist)
        // If neither matches this doesn't match and does nothing
        return Regex.Replace(input, @"(?<integer>\d)((?<significantDecimals>\.[0-9]*[1-9])0*\b)?(\.0+\b)?", "${integer}${significantDecimals}");
    }
}
