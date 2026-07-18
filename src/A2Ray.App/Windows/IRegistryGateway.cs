namespace A2Ray.App.Windows;

public sealed record RegistryValue(bool Exists, object? Value);

public interface IRegistryGateway
{
    RegistryValue GetCurrentUserValue(string subKey, string name) => new(false, null);

    void SetCurrentUserValue(string subKey, string name, object value);

    void DeleteCurrentUserValue(string subKey, string name);

    void NotifyInternetSettingsChanged()
    {
    }
}
