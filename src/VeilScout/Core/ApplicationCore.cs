using System.Security.Principal;

namespace VeilScout.Core;

public class ApplicationCore
{
    public static bool IsAppStartedAsAdministrator()
    {
        var windowsIdentity = new WindowsPrincipal(WindowsIdentity.GetCurrent());
        return windowsIdentity.IsInRole(WindowsBuiltInRole.Administrator);
    }
}