namespace GlobalKeyboardCapture.GS1;

/// <summary>Parses scanner element strings for the retail subset 01, 10, 17 and 21.</summary>
public sealed class Gs1Parser
{
    private const char Separator = '\u001D';
    private readonly TimeProvider _clock;

    /// <summary>Uses UTC year to resolve two-digit years in the interval [-49, +50].</summary>
    public Gs1Parser(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    /// <summary>Parses the exact scanner payload. Variable fields require ASCII 29 before another AI.</summary>
    public Gs1Result Parse(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        string? aim = null;
        string? gtin = null;
        string? batch = null;
        string? serial = null;
        DateOnly? expiry = null;
        var position = 0;
        Gs1Result Fail(Gs1Error error, int offset) => new(input, aim, error, offset);

        if (input.StartsWith(']'))
        {
            aim = input[..Math.Min(3, input.Length)];
            if (aim is not ("]C1" or "]d2" or "]Q3" or "]e0"))
                return Fail(Gs1Error.UnsupportedSymbology, 0);
            position = 3;
        }

        if (position == input.Length) return Fail(Gs1Error.Empty, position);
        while (position < input.Length)
        {
            var start = position;
            if (input.Length - start < 2) return Fail(Gs1Error.InvalidLength, start);
            var ai = input.Substring(position, 2);
            position += 2;
            if (ai is "01" or "17")
            {
                var size = ai == "01" ? 14 : 6;
                if (input.Length - position < size) return Fail(Gs1Error.InvalidLength, start);
                var digits = input.AsSpan(position, size);
                for (var i = 0; i < size; i++)
                    if (!char.IsAsciiDigit(digits[i])) return Fail(Gs1Error.InvalidCharacter, position + i);
                if (ai == "01")
                {
                    if (gtin is not null) return Fail(Gs1Error.DuplicateIdentifier, start);
                    var sum = 0;
                    for (var i = 0; i < 14; i++)
                        sum += (digits[i] - '0') * (i % 2 == 0 ? 3 : 1);
                    if (sum % 10 != 0) return Fail(Gs1Error.InvalidCheckDigit, position + 13);
                    gtin = digits.ToString();
                }
                else
                {
                    if (expiry.HasValue) return Fail(Gs1Error.DuplicateIdentifier, start);
                    expiry = DecodeDate(digits);
                    if (!expiry.HasValue) return Fail(Gs1Error.InvalidExpiration, start);
                }
                position += size;
            }
            else if (ai is "10" or "21")
            {
                var end = input.IndexOf(Separator, position);
                if (end < 0) end = input.Length;
                if (end - position is < 1 or > 20) return Fail(Gs1Error.InvalidLength, start);
                for (var i = position; i < end; i++)
                {
                    var c = input[i];
                    if (!char.IsAsciiLetterOrDigit(c) && !"!\"%&'()*+,-./:;<=>?_".Contains(c))
                        return Fail(Gs1Error.InvalidCharacter, i);
                }
                if (ai == "10")
                {
                    if (batch is not null) return Fail(Gs1Error.DuplicateIdentifier, start);
                    batch = input[position..end];
                }
                else
                {
                    if (serial is not null) return Fail(Gs1Error.DuplicateIdentifier, start);
                    serial = input[position..end];
                }
                position = end;
            }
            else return Fail(Gs1Error.UnsupportedIdentifier, start);

            if (position < input.Length && input[position] == Separator)
            {
                position++;
                if (position == input.Length || input[position] == Separator)
                    return Fail(Gs1Error.InvalidLength, position - 1);
            }
        }
        return gtin is null ? Fail(Gs1Error.MissingGtin, position)
            : new Gs1Result(input, aim, Gs1Error.None, -1, gtin, batch, serial, expiry);
    }

    private DateOnly? DecodeDate(ReadOnlySpan<char> digits)
    {
        var current = _clock.GetUtcNow().Year;
        var year = current / 100 * 100 + Pair(digits);
        if (year > current + 50) year -= 100;
        if (year < current - 49) year += 100;
        var month = Pair(digits[2..]);
        var day = Pair(digits[4..]);
        if (year is < 1 or > 9999 || month is < 1 or > 12) return null;
        var last = DateTime.DaysInMonth(year, month);
        return day > last ? null : new DateOnly(year, month, day == 0 ? last : day);

        static int Pair(ReadOnlySpan<char> data) => (data[0] - '0') * 10 + data[1] - '0';
    }
}
