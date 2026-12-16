using System.Net;
using System.Runtime.InteropServices;
using System.Security;

namespace Crypton.LockoutFinder.Core;

public static class CredHelper
{
    /// <summary>DOMAIN\user veya user@domain → (domain, user). Domain yoksa domain boş.</summary>
    public static (string Domain, string User) SplitUser(string userName)
    {
        userName = userName.Trim();
        var slash = userName.IndexOf('\\');
        if (slash > 0)
            return (userName[..slash], userName[(slash + 1)..]);
        var at = userName.IndexOf('@');
        if (at > 0)
            return (userName[(at + 1)..], userName[..at]);
        return ("", userName);
    }

    public static NetworkCredential ToNetworkCredential(SavedCredential cred)
    {
        var (domain, user) = SplitUser(cred.UserName);
        var pwd = SecureToString(cred.Password);
        return string.IsNullOrEmpty(domain)
            ? new NetworkCredential(user, pwd)
            : new NetworkCredential(user, pwd, domain);
    }

    public static string SecureToString(SecureString s)
    {
        var ptr = Marshal.SecureStringToGlobalAllocUnicode(s);
        try { return Marshal.PtrToStringUni(ptr) ?? ""; }
        finally { Marshal.ZeroFreeGlobalAllocUnicode(ptr); }
    }
}
