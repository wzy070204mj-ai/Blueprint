using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Blueprint 卸载程序")]
[assembly: AssemblyProduct("Blueprint")]
[assembly: AssemblyVersion("1.1.0.0")]

static class BlueprintUninstall {
    const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Blueprint";
    const string TaskName = "Blueprint";

    static readonly string[] ManagedProgramFiles = {
        "Blueprint.exe", "BlueControl.exe", "BlueIsland.exe", "BlueDock.exe", "BlueClock.exe",
        "BlueHub.exe", "BlueEditor.exe", "BlueNotes.exe", "BlueVoice.exe", "BlueChat.exe",
        "BlueprintStart.exe", "BluePet.exe", "BlueSwitch.exe",
        "EdgeL.png", "EdgeC.png", "EdgeR.png", "Tide.png", "Files.png",
        "AllApps.png", "Manage.png", "Grid.png", "Trash.png", "Desktop.png",
        "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll", "WebView2Loader.dll",
        ".blueprint-install", "startup-error.txt", "control-error.txt", "island-error.log"
    };

    static readonly string[] ManagedSubDirs = {
        "Wallpaper", "BluePulse", "Pet", "Speech"
    };

    static readonly string[] BuiltinNativeIcons = {
        "AllApps-plain.png", "Manage-plain.png", "Grid-plain.png",
        "Trash-plain.png", "Desktop-plain.png", "Files-plain.png"
    };

    [STAThread]
    static int Main(string[] args) {
        bool quiet = false;
        bool purge = false;
        bool noReg = false;
        string targetDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');

        foreach (var raw in args) {
            string a = raw.Trim();
            if (a.Equals("/quiet", StringComparison.OrdinalIgnoreCase) || a.Equals("--quiet", StringComparison.OrdinalIgnoreCase)) quiet = true;
            else if (a.Equals("/purge", StringComparison.OrdinalIgnoreCase) || a.Equals("--purge", StringComparison.OrdinalIgnoreCase)) purge = true;
            else if (a.Equals("/noreg", StringComparison.OrdinalIgnoreCase)) noReg = true;
            else if (a.StartsWith("/dir:", StringComparison.OrdinalIgnoreCase)) targetDir = a.Substring(5).Trim('"').TrimEnd('\\', '/');
        }

        targetDir = Path.GetFullPath(targetDir);
        string selfExe = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);

        if (!string.Equals(Path.GetDirectoryName(selfExe), targetDir, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(Path.Combine(targetDir, ".blueprint-install"))) return 2;
        if (!quiet) {
            var confirm = MessageBox.Show(
                "确定要卸载 Blueprint 吗？\n\n安装目录：\n" + targetDir,
                "卸载 Blueprint",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return 0;

            var askPurge = MessageBox.Show(
                "是否同时删除个人数据（配置、记事、暂存、桌宠设置、壁纸库与备份）？\n\n选择「否」将仅卸载程序并保留你的个人数据。",
                "卸载 Blueprint",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            purge = (askPurge == DialogResult.Yes);
        }

        try {
            if (!noReg) StopAllInDirectory(targetDir, selfExe);

            if (!noReg) {
                RemoveAutoStartIfMatches(targetDir);
                RemoveShortcutsIfMatches(targetDir);
                RemoveUninstallRegistryIfMatches(targetDir);
            }

            if (purge) {
                DeleteEverythingExceptSelf(targetDir, selfExe);
            } else {
                DeleteProgramFilesOnly(targetDir, selfExe);
            }

            ScheduleSelfCleanup(targetDir, selfExe, false);

            if (!quiet) {
                MessageBox.Show(
                    purge ? "Blueprint 及个人数据已卸载完成。" : "Blueprint 程序已卸载，个人数据已保留在原目录。",
                    "Blueprint",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            return 0;
        } catch (Exception ex) {
            if (!quiet) MessageBox.Show("卸载失败：\n" + ex.Message, "Blueprint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static bool IsUnderDir(string filePath, string dir) {
        if (string.IsNullOrEmpty(filePath)) return false;
        string full = Path.GetFullPath(filePath);
        string prefix = dir.TrimEnd('\\') + "\\";
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    static void StopAllInDirectory(string dir, string selfExe) {
        string bpExe = Path.Combine(dir, "Blueprint.exe");
        string ctrlExe = Path.Combine(dir, "BlueControl.exe");
        string petExe = Path.Combine(dir, "BluePet.exe");

        try {
            string stopper = File.Exists(bpExe) ? bpExe : (File.Exists(ctrlExe) ? ctrlExe : null);
            if (stopper != null) {
                using (var p = Process.Start(new ProcessStartInfo(stopper, "stop") { WorkingDirectory = dir, UseShellExecute = false })) {
                    if (p != null) p.WaitForExit(12000);
                }
            }
        } catch { }

        try {
            if (File.Exists(petExe)) {
                using (var p = Process.Start(new ProcessStartInfo(petExe, "stop") { WorkingDirectory = dir, UseShellExecute = false })) {
                    if (p != null) p.WaitForExit(4000);
                }
            }
        } catch { }

        int selfPid = Process.GetCurrentProcess().Id;
        for (int round = 0; round < 3; round++) {
            var remaining = new List<Process>();
            foreach (var proc in Process.GetProcesses()) {
                try {
                    if (proc.Id == selfPid) { proc.Dispose(); continue; }
                    string path = proc.MainModule.FileName;
                    if (proc.ProcessName.StartsWith("Blue", StringComparison.OrdinalIgnoreCase) && IsUnderDir(path, dir) && !string.Equals(Path.GetFullPath(path), selfExe, StringComparison.OrdinalIgnoreCase)) {
                        remaining.Add(proc);
                    } else {
                        proc.Dispose();
                    }
                } catch {
                    proc.Dispose();
                }
            }
            if (remaining.Count == 0) break;
            foreach (var proc in remaining) {
                try {
                    if (round == 0 && proc.MainWindowHandle != IntPtr.Zero) {
                        proc.CloseMainWindow();
                        proc.WaitForExit(1200);
                    }
                    if (!proc.HasExited) {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                } catch { }
                finally { proc.Dispose(); }
            }
            Thread.Sleep(250);
        }
    }

    static void RemoveAutoStartIfMatches(string dir) {
        string startExe = Path.Combine(dir, "BlueprintStart.exe");
        try {
            string startupLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Blueprint.lnk");
            DeleteShortcutIfTargetMatches(startupLink, dir);
            string legacyLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Blue Desktop.lnk");
            DeleteShortcutIfTargetMatches(legacyLink, dir);
        } catch { }

        try {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            dynamic folder = service.GetFolder("\\");
            dynamic task = folder.GetTask(TaskName);
            string actionPath = (string)task.Definition.Actions.Item(1).Path;
            if (string.Equals(Path.GetFullPath(actionPath), Path.GetFullPath(startExe), StringComparison.OrdinalIgnoreCase)) {
                folder.DeleteTask(TaskName, 0);
            }
        } catch { }
    }

    static void RemoveShortcutsIfMatches(string dir) {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string[] names = { "Blueprint.lnk", "Blueprint Notes.lnk", "Blue Desktop.lnk", "Blue Notes.lnk" };
        foreach (var n in names) {
            DeleteShortcutIfTargetMatches(Path.Combine(programs, n), dir);
        }
    }

    static void DeleteShortcutIfTargetMatches(string lnkPath, string dir) {
        try {
            if (!File.Exists(lnkPath)) return;
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic sc = shell.CreateShortcut(lnkPath);
            string target = (string)sc.TargetPath;
            if (IsUnderDir(target, dir)) File.Delete(lnkPath);
        } catch { }
    }

    static void RemoveUninstallRegistryIfMatches(string dir) {
        try {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallRegKey, false)) {
                if (key == null) return;
                string loc = key.GetValue("InstallLocation") as string;
                if (!string.IsNullOrEmpty(loc) &&
                    string.Equals(Path.GetFullPath(loc.TrimEnd('\\')), Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false);
                }
            }
        } catch { }
    }

    static void DeleteProgramFilesOnly(string dir, string selfExe) {
        foreach (var rel in ManagedProgramFiles) {
            string p = Path.Combine(dir, rel);
            if (File.Exists(p) && !string.Equals(Path.GetFullPath(p), selfExe, StringComparison.OrdinalIgnoreCase)) {
                try { File.Delete(p); } catch { }
            }
        }
        using (var input = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("files.txt"))) {
            string name;
            while ((name = input.ReadLine()) != null) {
                string path = Path.GetFullPath(Path.Combine(dir, name));
                if (!IsUnderDir(path, dir) || path.Equals(selfExe, StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Applications.xml", StringComparison.OrdinalIgnoreCase)) continue;
                File.Delete(path);
                for (string parent = Path.GetDirectoryName(path); IsUnderDir(parent, dir) && Directory.Exists(parent)
                    && Directory.GetFileSystemEntries(parent).Length == 0; parent = Path.GetDirectoryName(parent))
                    Directory.Delete(parent);
            }
        }
        foreach (var sub in ManagedSubDirs) {
            string p = Path.Combine(dir, sub);
            if (Directory.Exists(p)) {
                try { Directory.Delete(p, false); } catch { }
            }
        }
        string nativeDir = Path.Combine(dir, "Native");
        if (Directory.Exists(nativeDir)) {
            foreach (var ic in BuiltinNativeIcons) {
                string p = Path.Combine(nativeDir, ic);
                if (File.Exists(p)) { try { File.Delete(p); } catch { } }
            }
            try { if (Directory.GetFileSystemEntries(nativeDir).Length == 0) Directory.Delete(nativeDir); } catch { }
        }
    }

    static void DeleteEverythingExceptSelf(string dir, string selfExe) {
        if (!Directory.Exists(dir)) return;
        foreach (var sub in Directory.GetDirectories(dir)) {
            try { Directory.Delete(sub, true); } catch { }
        }
        foreach (var file in Directory.GetFiles(dir)) {
            if (string.Equals(Path.GetFullPath(file), selfExe, StringComparison.OrdinalIgnoreCase)) continue;
            try { File.Delete(file); } catch { }
        }
    }

    static void ScheduleSelfCleanup(string dir, string selfExe, bool purge) {
        if (!IsUnderDir(selfExe, dir)) {
            if (purge && Directory.Exists(dir)) {
                try { Directory.Delete(dir, true); } catch { }
            }
            return;
        }
        string cmd = purge
            ? string.Format("/c ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\" >nul 2>nul & rmdir /s /q \"{1}\" >nul 2>nul", selfExe, dir)
            : string.Format("/c ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\" >nul 2>nul & rmdir \"{1}\" >nul 2>nul", selfExe, dir);
        Process.Start(new ProcessStartInfo("cmd.exe", cmd) {
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false
        });
    }
}
