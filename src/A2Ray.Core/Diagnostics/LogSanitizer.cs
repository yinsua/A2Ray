using System.Text.RegularExpressions;

namespace A2Ray.Core.Diagnostics;

public static partial class LogSanitizer
{
    public static string Redact(string message)
    {
        var withoutUserInfo = ProxyUserInfoRegex().Replace(message, "$1://***@$3");
        return TokenRegex().Replace(withoutUserInfo, "$1=***");
    }

    [GeneratedRegex("(vmess|vless|trojan|ss)://([^@]+)@([^\\s#?]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ProxyUserInfoRegex();

    [GeneratedRegex("(token|key|secret|password)=([^&\\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex TokenRegex();
}
