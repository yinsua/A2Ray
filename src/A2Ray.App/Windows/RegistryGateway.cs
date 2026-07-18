using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace A2Ray.App.Windows;

public sealed class RegistryGateway : IRegistryGateway
{
    private const int InternetOptionRefresh = 37;
    private const int InternetOptionSettingsChanged = 39;

    public RegistryValue GetCurrentUserValue(string subKey, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(subKey);
        if (key is null || !key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return new RegistryValue(false, null);
        }

        return new RegistryValue(
            true,
            key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
    }

    public void SetCurrentUserValue(string subKey, string name, object value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey);
        key.SetValue(name, value);
    }

    public void DeleteCurrentUserValue(string subKey, string name)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey);
        key.DeleteValue(name, throwOnMissingValue: false);
    }

    public void NotifyInternetSettingsChanged()
    {
        InternetSetOption(IntPtr.Zero, InternetOptionSettingsChanged, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, InternetOptionRefresh, IntPtr.Zero, 0);
    }

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(
        IntPtr internetHandle,
        int option,
        IntPtr buffer,
        int bufferLength);
}
