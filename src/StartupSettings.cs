using System;
using System.IO;
using System.Runtime.InteropServices;

sealed class StartupSettings
{
    internal const string LoginArgument = "--login";
    readonly string executable;
    readonly string shortcutPath;
    readonly string autoDockPath;

    public StartupSettings(string executable, string startupFolder = null, string settingsFolder = null)
    {
        this.executable = executable;
        var folder = startupFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        shortcutPath = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "WaveDock.lnk");
        autoDockPath = Path.Combine(settingsFolder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WaveDock"), "auto-dock");
    }

    public bool LaunchAtLogin
    {
        get
        {
            if (!File.Exists(shortcutPath)) return false;
            return WithShortcut(shortcut => StringComparer.OrdinalIgnoreCase.Equals((string)shortcut.TargetPath, executable)
                && StringComparer.Ordinal.Equals((string)shortcut.Arguments, LoginArgument));
        }
        set
        {
            if (shortcutPath == null) throw new InvalidOperationException("Không tìm thấy thư mục Khởi động của Windows.");
            if (!value)
            {
                if (File.Exists(shortcutPath)) File.Delete(shortcutPath);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
            WithShortcut(shortcut =>
            {
                shortcut.TargetPath = executable;
                shortcut.Arguments = LoginArgument;
                shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
                shortcut.Description = "WaveDock";
                shortcut.Save();
                return true;
            });
        }
    }

    bool WithShortcut(Func<dynamic, bool> action)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) throw new InvalidOperationException("Windows không hỗ trợ tạo lối tắt khởi động.");
        object shell = Activator.CreateInstance(shellType);
        try
        {
            object shortcut = ((dynamic)shell).CreateShortcut(shortcutPath);
            try { return action(shortcut); }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    public bool AutoDock
    {
        get { return File.Exists(autoDockPath); }
        set
        {
            if (!value)
            {
                if (File.Exists(autoDockPath)) File.Delete(autoDockPath);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(autoDockPath));
            using (File.Create(autoDockPath)) { }
        }
    }

    public bool ShouldActivate(bool login)
    {
        return login && AutoDock && LaunchAtLogin;
    }
}
