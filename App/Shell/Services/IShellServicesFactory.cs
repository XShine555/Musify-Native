namespace Musify.Native.Shell.Services
{
    public interface IShellServicesFactory
    {
        ShellServices Create(MainView view);
    }
}
