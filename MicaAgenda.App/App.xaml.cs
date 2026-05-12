using System.Windows;

namespace MicaAgenda.App;

public partial class App : Application
{
    public App()
    {
        EnsureWindirForWpf();
    }

    private static void EnsureWindirForWpf()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("windir")))
        {
            return;
        }

        var systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        Environment.SetEnvironmentVariable("windir", string.IsNullOrWhiteSpace(systemRoot) ? @"C:\Windows" : systemRoot);
    }
}
