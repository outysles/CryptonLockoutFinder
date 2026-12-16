using System.DirectoryServices.Protocols;
using System.Runtime.InteropServices;

namespace Crypton.LockoutFinder.Core;

public static class LfErrors
{
    public static string ToTurkish(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException!)
        {
            if (e is OperationCanceledException) return "İşlem iptal edildi.";
            if (e is DirectoryOperationException doe)
                return $"LDAP hatası: {doe.Message}";
            if (e is LdapException le)
                return $"LDAP bağlantı hatası ({le.ErrorCode}): {le.Message}";
            if (e is UnauthorizedAccessException)
                return "Yetki yok. Kaynaklara erişim için uygun kimlik bilgisi ve Security günlüğü okuma hakkı gerekir.";
            if (e is TimeoutException)
                return "Zaman aşımı. Sunucu yanıt vermedi.";
            if (e is COMException com)
                return $"Windows hatası (0x{com.HResult:X8}): {com.Message}";
            if (e is InvalidOperationException && e.Message.Contains("Event", StringComparison.OrdinalIgnoreCase))
                return $"Olay günlüğü: {e.Message}";
        }
        return ex.GetBaseException().Message;
    }
}
