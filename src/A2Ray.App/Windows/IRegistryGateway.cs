namespace A2Ray.App.Windows;

public interface IRegistryGateway
{
    void SetCurrentUserValue(string subKey, string name, object value);

    void DeleteCurrentUserValue(string subKey, string name);
}
