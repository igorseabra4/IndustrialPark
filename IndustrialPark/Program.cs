using IndustrialPark.ArchiveEditors;
using IndustrialPark.Archives;
using IndustrialPark.SaveFile;
using IndustrialPark.Sdl;
using IndustrialPark.Undo;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Windows.Forms;

namespace IndustrialPark;

public static class Program
{
    public static MainForm MainForm;
    public static ArchiveEditorManager ArchiveManager;
    public static List<ArchiveEditor> ArchiveEditors => ArchiveManager.ArchiveEditors;
    public static AssetEditorManager EditorManager;
    public static NameRepository NameRepository;
    public static Logger Logger;
    public static SharpRenderer Renderer;
    public static TextureManager TextureManager;
    public static ViewConfig ViewConfig;
    public static ViewControls ViewControls;
    public static AboutBox AboutBox;
    public static UserTemplateManager UserTemplateManager;
    public static UndoBuffer UndoBuffer;
    public static BuildISO BuildISO;
    public static HansMainForm HansMainForm;
    public static AssetIDGenerator AssetIDGenerator;

    public static bool IsDarkMode;

    [ModuleInitializer]
    internal static void InitializeAssemblyResolver()
    {
        AssemblyLoadContext.Default.Resolving += ResolveDependencyAssembly;
    }

    private static Assembly ResolveDependencyAssembly(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        string assemblyPath = Path.Combine(AppContext.BaseDirectory, "Library", assemblyName.Name + ".dll");
        return File.Exists(assemblyPath) ? context.LoadFromAssemblyPath(assemblyPath) : null;
    }

    [STAThread]
    static void Main()
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-us");

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Application.SetDefaultFont(new Font(new FontFamily("Microsoft Sans Serif"), 8.25f));

        IPSettings ipSettings = LoadSettingsFile();

        UndoBuffer = new UndoBuffer();

        // Force Classic or Dark mode, because System mode mixes colors from both modes if the system mode is changed with the application running.
        IsDarkMode = GetIsDarkMode(ipSettings.ColorMode);
        Application.SetColorMode(IsDarkMode ? SystemColorMode.Dark : SystemColorMode.Classic);

        ArchiveManager = new ArchiveEditorManager();
        TextureManager = new TextureManager();
        EditorManager = new AssetEditorManager();
        NameRepository = new NameRepository();
        Logger = new Logger();

        try
        {
            MainForm = new MainForm(ipSettings);
        }
        catch (GraphicsBackendException e)
        {
            MessageBox.Show($"{e.Message}\n\nTo use automatic backend selection, set GraphicsBackend to \"Automatic\" in:\n{MainForm.PathToSettings}",
                "Graphics Backend Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        ViewConfig = new ViewConfig();
        ViewControls = new ViewControls();
        AboutBox = new AboutBox();
        UserTemplateManager = new UserTemplateManager();
        Application.Run(MainForm);
    }

    private static IPSettings LoadSettingsFile()
    {
        if (File.Exists(MainForm.PathToSettings))
        {
            try
            {
                return JsonConvert.DeserializeObject<IPSettings>(File.ReadAllText(MainForm.PathToSettings));
            }
            catch
            {
            }
        }
        return new IPSettings();
    }

    private static bool GetIsDarkMode(SystemColorMode ipLocalColorMode)
    {
        switch (ipLocalColorMode)
        {
            case SystemColorMode.Dark:
                return true;
            case SystemColorMode.Classic:
                return false;
        }

        object value = Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme",
            1);

        return Convert.ToInt32(value) == 0;
    }

    public static string ResourcesFolder => Path.Combine(Application.StartupPath, "Resources");
}
