namespace PsychomotorTesting.Infrastructure.Authentication;
public static class CandidateIdentity
{
    public static string NormalizeCnic(string value)
    {
        var raw=value.Trim();
        var v=raw.Replace("-","");
        if(v.Length!=13 || !v.All(char.IsAsciiDigit) || (raw!=v && raw!=FormatCnic(v))) throw new ArgumentException("Enter a CNIC containing 13 digits.");
        return v;
    }
    public static string FormatCnic(string digits) => digits.Length==13 ? digits[..5]+"-"+digits[5..12]+"-"+digits[12..] : digits;
    public static string NormalizeMobile(string value)
    {
        var v=value.Trim().Replace(" ","").Replace("-","");
        if(v.StartsWith("03",StringComparison.Ordinal) && v.Length==11) v="+92"+v[1..];
        if(v.Length!=13 || !v.StartsWith("+923",StringComparison.Ordinal) || !v[1..].All(char.IsAsciiDigit))
            throw new ArgumentException("Enter a Pakistani mobile number (03XXXXXXXXX or +923XXXXXXXXX).");
        return v;
    }
}
