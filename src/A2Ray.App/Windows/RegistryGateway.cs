using Microsoft.Win32;

namespace A2Ray.App.Windows;

public sealed class RegistryGateway : IRegistryGateway
{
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
}
