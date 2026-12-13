using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Windows.Forms;

namespace IndustrialPark.SaveFile;

internal static class HansProgram
{
    [ModuleInitializer]
    internal static void InitializeAssemblyResolver()
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Library", name.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
    }

    [STAThread]
    private static void Main()
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-us");
        ApplicationConfiguration.Initialize();
        Application.Run(new HansMainForm());
    }
}
