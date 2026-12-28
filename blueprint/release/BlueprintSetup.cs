using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Blueprint 安装程序")]
[assembly: AssemblyProduct("Blueprint")]
[assembly: AssemblyVersion("1.1.0.0")]

sealed class SubStream : Stream {
    readonly Stream inner;
    readonly long start;
    readonly long length;
    long pos;

    public SubStream(Stream inner, long start, long length) {
        this.inner = inner;
        this.start = start;
        this.length = length;
        this.inner.Position = start;
    }

    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return true; } }
    public override bool CanWrite { get { return false; } }
    public override long Length { get { return length; } }
    public override long Position {
        get { return pos; }
        set { Seek(value, SeekOrigin.Begin); }
    }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) {
        long remain = length - pos;
        if (remain <= 0) return 0;
        if (count > remain) count = (int)remain;
        inner.Position = start + pos;
        int n = inner.Read(buffer, offset, count);
        pos += n;
        return n;
    }
    public override long Seek(long offset, SeekOrigin origin) {
        long next = origin == SeekOrigin.Begin ? offset : (origin == SeekOrigin.Current ? pos + offset : length + offset);
        if (next < 0 || next > length) throw new IOException("安装包数据偏移越界。");
        pos = next;
        inner.Position = start + pos;
        return pos;
    }
    public override void SetLength(long value) { throw new NotSupportedException(); }
    public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
}

static class BlueprintSetup {
    const string AppVersion = "1.1.0";
    const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Blueprint";
    static readonly byte[] FooterMagic = Encoding.ASCII.GetBytes("BPPKG001");

    [STAThread]
    static int Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        bool quiet = false;
        bool noStart = false;
        bool noBoot = false;
        bool noReg = false;
        bool uninstall = false;
        bool purge = false;
        string targetDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BlueDesktop");

        foreach (var raw in args) {
            string a = raw.Trim();
            if (a.Equals("/quiet", StringComparison.OrdinalIgnoreCase) || a.Equals("--quiet", StringComparison.OrdinalIgnoreCase) || a.Equals("/S", StringComparison.OrdinalIgnoreCase)) quiet = true;
            else if (a.Equals("/nostart", StringComparison.OrdinalIgnoreCase)) noStart = true;
            else if (a.Equals("/noboot", StringComparison.OrdinalIgnoreCase)) noBoot = true;
            else if (a.Equals("/noreg", StringComparison.OrdinalIgnoreCase)) noReg = true;
            else if (a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
            else if (a.Equals("/purge", StringComparison.OrdinalIgnoreCase)) purge = true;
            else if (a.StartsWith("/dir:", StringComparison.OrdinalIgnoreCase)) targetDir = a.Substring(5).Trim('"');
        }

        targetDir = Path.GetFullPath(targetDir.TrimEnd('\\', '/'));

        if (uninstall) {
            string uninst = Path.Combine(targetDir, "BlueprintUninstall.exe");
            if (!File.Exists(uninst)) {
                if (!quiet) MessageBox.Show("未在指定目录找到 Blueprint 卸载程序：\n" + targetDir, "Blueprint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
            var pass = new List<string>();
            if (quiet) pass.Add("/quiet");
            if (purge) pass.Add("/purge");
            if (noReg) pass.Add("/noreg");
            pass.Add("/dir:\"" + targetDir + "\"");
            using (var p = Process.Start(new ProcessStartInfo(uninst, string.Join(" ", pass)) { UseShellExecute = false })) {
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        if (quiet) {
            try {
                Install(targetDir, !noBoot, !noStart, !noReg, null);
                return 0;
            } catch (Exception ex) {
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Blueprint-Setup-Error.txt"), ex.ToString()); } catch { }
                return 1;
            }
        }

        return RunWizard(targetDir, !noBoot, !noStart, !noReg);
    }

    static int RunWizard(string defaultDir, bool defaultBoot, bool defaultLaunch, bool writeReg) {
        bool isUpgrade = File.Exists(Path.Combine(defaultDir, "Blueprint.exe")) || File.Exists(Path.Combine(defaultDir, "BlueControl.exe"));
        if (isUpgrade) defaultBoot = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Blueprint.lnk"));
        bool hasWebView2 = CheckWebView2Installed();

        var form = new Form {
            Text = "Blueprint  " + AppVersion + "  ·  安装程序",
            Width = 540,
            Height = 380,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.FromArgb(18, 22, 36),
            ForeColor = Color.FromArgb(238, 242, 255),
            Font = new Font("Microsoft YaHei UI", 9.5f)
        };
        try { form.Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

        var title = new Label {
            Text = isUpgrade ? "升级 Blueprint" : "安装 Blueprint",
            Font = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold),
            ForeColor = Color.FromArgb(140, 220, 255),
            Left = 28, Top = 22, Width = 470, Height = 36
        };
        var subtitle = new Label {
            Text = isUpgrade
                ? "检测到已安装的版本。本次升级将更新程序与内置资源，保留你的个人配置、应用栏、记事与备份。"
                : "Windows 11 桌面增强套件：动态壁纸、灵动岛、应用栏、控制舱、任务浮窗、语音与桌宠。",
            ForeColor = Color.FromArgb(180, 194, 225),
            Left = 28, Top = 62, Width = 475, Height = 44
        };

        var dirLabel = new Label { Text = "安装目录", Left = 28, Top = 114, Width = 100, ForeColor = Color.FromArgb(200, 212, 240) };
        var dirBox = new TextBox {
            Text = defaultDir,
            Left = 28, Top = 138, Width = 390,
            BackColor = Color.FromArgb(30, 36, 58),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };
        var browse = new Button {
            Text = "浏览...",
            Left = 426, Top = 136, Width = 76, Height = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(46, 54, 84),
            ForeColor = Color.White
        };
        browse.FlatAppearance.BorderSize = 0;
        browse.Click += (s, e) => {
            using (var dlg = new FolderBrowserDialog { Description = "选择 Blueprint 安装目录", SelectedPath = dirBox.Text }) {
                if (dlg.ShowDialog(form) == DialogResult.OK) dirBox.Text = dlg.SelectedPath;
            }
        };

        var cbBoot = new CheckBox {
            Text = "开机自动启动 Blueprint 常驻组件",
            Checked = defaultBoot,
            Left = 28, Top = 180, Width = 460,
            ForeColor = Color.FromArgb(220, 228, 248)
        };
        var cbLaunch = new CheckBox {
            Text = "安装完成后立即启动 Blueprint 控制中心",
            Checked = defaultLaunch,
            Left = 28, Top = 208, Width = 460,
            ForeColor = Color.FromArgb(220, 228, 248)
        };

        var warn = new Label {
            Text = hasWebView2
                ? "环境检查：已检测到 Microsoft Edge WebView2 Runtime。"
                : "提示：未检测到 WebView2 Runtime，动态壁纸需要它才能运行（安装完成后可从微软官网安装）。",
            ForeColor = hasWebView2 ? Color.FromArgb(131, 227, 194) : Color.FromArgb(255, 200, 120),
            Left = 28, Top = 240, Width = 475, Height = 34
        };

        var progress = new ProgressBar { Left = 28, Top = 280, Width = 474, Height = 12, Minimum = 0, Maximum = 100, Visible = false };
        var status = new Label { Text = "", Left = 28, Top = 296, Width = 310, Height = 24, ForeColor = Color.FromArgb(170, 188, 224) };

        var btnInstall = new Button {
            Text = isUpgrade ? "立即升级" : "开始安装",
            Left = 392, Top = 292, Width = 110, Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(88, 101, 242),
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
        };
        btnInstall.FlatAppearance.BorderSize = 0;

        form.FormClosing += (s,e) => { if (!btnInstall.Enabled && progress.Value < 100) e.Cancel = true; };
        int exitCode = 0;
        btnInstall.Click += (s, e) => {
            string dest = dirBox.Text.Trim();
            if (string.IsNullOrEmpty(dest)) {
                MessageBox.Show(form, "请选择有效的安装目录。", "Blueprint");
                return;
            }
            btnInstall.Enabled = false;
            browse.Enabled = false;
            dirBox.Enabled = false;
            cbBoot.Enabled = false;
            cbLaunch.Enabled = false;
            progress.Visible = true;
            status.Text = "正在准备安装...";

            bool doBoot = cbBoot.Checked;
            bool doLaunch = cbLaunch.Checked;

            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    Install(dest, doBoot, doLaunch, writeReg, (pct, msg) => {
                        form.BeginInvoke((Action)(() => {
                            progress.Value = Math.Max(0, Math.Min(100, pct));
                            status.Text = msg;
                        }));
                    });
                    form.BeginInvoke((Action)(() => {
                        exitCode = 0;
                        progress.Value = 100;
                        status.Text = "安装完成。";
                        MessageBox.Show(form, isUpgrade ? "Blueprint 已升级完成。" : "Blueprint 安装完成！", "Blueprint", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        form.Close();
                    }));
                } catch (Exception ex) {
                    exitCode = 1;
                    form.BeginInvoke((Action)(() => {
                        btnInstall.Enabled = true;
                        browse.Enabled = true;
                        dirBox.Enabled = true;
                        cbBoot.Enabled = true;
                        cbLaunch.Enabled = true;
                        status.Text = "安装失败";
                        MessageBox.Show(form, "安装过程中出错：\n" + ex.Message, "Blueprint", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
        };

        form.Controls.AddRange(new Control[] { title, subtitle, dirLabel, dirBox, browse, cbBoot, cbLaunch, warn, progress, status, btnInstall });
        Application.Run(form);
        return exitCode;
    }

    static bool CheckWebView2Installed() {
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86,
                                        Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData }) {
            string root = Path.Combine(Environment.GetFolderPath(folder), @"Microsoft\EdgeWebView\Application");
            try {
                if (Directory.Exists(root) && Array.Exists(Directory.GetDirectories(root),
                    version => File.Exists(Path.Combine(version, "msedgewebview2.exe")))) return true;
            } catch (IOException) { }
              catch (UnauthorizedAccessException) { }
        }
        return false;
    }

    static bool IsUnderDir(string filePath, string dir) {
        if (string.IsNullOrEmpty(filePath)) return false;
        string full = Path.GetFullPath(filePath);
        string prefix = dir.TrimEnd('\\') + "\\";
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    static void StopExistingInDir(string dir) {
        if (!Directory.Exists(dir)) return;
        string bpExe = Path.Combine(dir, "Blueprint.exe");
        string ctrlExe = Path.Combine(dir, "BlueControl.exe");
        string petExe = Path.Combine(dir, "BluePet.exe");

        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses()) {
            using (p) try {
                if (p.ProcessName.StartsWith("Blue", StringComparison.OrdinalIgnoreCase) && IsUnderDir(p.MainModule.FileName, dir))
                    active.Add(p.ProcessName);
            } catch { }
        }
        if (active.Count == 0) return;
        if (active.Contains("BlueNotes") || active.Contains("BlueEditor"))
            throw new IOException("请先保存并关闭记事和应用栏管理窗口，再继续升级。");
        try {
            string stopper = File.Exists(bpExe) ? bpExe : (File.Exists(ctrlExe) ? ctrlExe : null);
            if (stopper != null) {
                using (var p = Process.Start(new ProcessStartInfo(stopper, "stop") { WorkingDirectory = dir, UseShellExecute = false })) {
                    if (p != null) p.WaitForExit(12000);
                }
            }
        } catch { }

        try {
            if (active.Contains("BluePet") && File.Exists(petExe)) {
                using (var p = Process.Start(new ProcessStartInfo(petExe, "stop") { WorkingDirectory = dir, UseShellExecute = false })) {
                    if (p != null) p.WaitForExit(4000);
                }
            }
        } catch { }

        int selfPid = Process.GetCurrentProcess().Id;
        for (int round = 0; round < 3; round++) {
            var list = new List<Process>();
            foreach (var proc in Process.GetProcesses()) {
                try {
                    if (proc.Id == selfPid) { proc.Dispose(); continue; }
                    if (active.Contains(proc.ProcessName) && IsUnderDir(proc.MainModule.FileName, dir)) list.Add(proc);
                    else proc.Dispose();
                } catch { proc.Dispose(); }
            }
            if (list.Count == 0) break;
            foreach (var proc in list) {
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

    static void OpenPayload(string selfPath, out FileStream fs, out SubStream sub) {
        fs = File.OpenRead(selfPath);
        if (fs.Length < 24) throw new InvalidDataException("安装包数据不完整。");
        fs.Seek(-24, SeekOrigin.End);
        byte[] footer = new byte[24];
        if (fs.Read(footer, 0, 24) != 24) throw new InvalidDataException("无法读取安装包索引。");
        for (int i = 0; i < 8; i++) {
            if (footer[16 + i] != FooterMagic[i]) throw new InvalidDataException("安装包校验签名无效。");
        }
        long offset = BitConverter.ToInt64(footer, 0);
        long length = BitConverter.ToInt64(footer, 8);
        if (offset <= 0 || length <= 0 || offset != fs.Length - 24 - length) {
            throw new InvalidDataException("安装包数据段范围无效。");
        }
        sub = new SubStream(fs, offset, length);
    }

    static bool ShouldPreserveOnUpgrade(string entryName) {
        string norm = entryName.Replace('\\', '/');
        if (norm.Equals("Applications.xml", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("Config/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("Apps/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("Notes/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("ChatProfiles/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("Backups/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.StartsWith("Library/", StringComparison.OrdinalIgnoreCase)) return true;
        if (norm.Equals("Stash.xml", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static void Install(string dir, bool enableBoot, bool launchAfter, bool writeSystemIntegration, Action<int, string> report) {
        if (report != null) report(5, "正在停止当前目录中的旧进程...");
        dir = Path.GetFullPath(dir).TrimEnd('\\', '/');
        if (dir.Length < 4 || dir.Length > 140 || dir.Contains("%"))
            throw new IOException("请选择较短的独立安装目录，例如本地应用目录下的 BlueDesktop。");
        Directory.CreateDirectory(dir);
        if (Directory.GetFileSystemEntries(dir).Length > 0 &&
            !File.Exists(Path.Combine(dir, "Blueprint.exe")) && !File.Exists(Path.Combine(dir, "BlueControl.exe")) &&
            !File.Exists(Path.Combine(dir, "Applications.xml")) && !File.Exists(Path.Combine(dir, ".blueprint-install")))
            throw new IOException("该目录中已有其他文件，请选择空文件夹或 Blueprint 安装目录。");
        if (writeSystemIntegration) StopExistingInDir(dir);

        if (report != null) report(12, "正在解压 Blueprint 组件与资源...");
        string selfPath = Assembly.GetExecutingAssembly().Location;
        long totalBytes = 0;
        FileStream fs = null;
        SubStream sub = null;
        try {
            OpenPayload(selfPath, out fs, out sub);
            using (var zip = new ZipArchive(sub, ZipArchiveMode.Read)) {
                int total = Math.Max(1, zip.Entries.Count);
                int done = 0;
                string fullDirPrefix = Path.GetFullPath(dir).TrimEnd('\\') + "\\";

                foreach (var entry in zip.Entries) {
                    done++;
                    if (string.IsNullOrEmpty(entry.Name)) {
                        string dirOnly = Path.GetFullPath(Path.Combine(dir, entry.FullName));
                        if (dirOnly.StartsWith(fullDirPrefix, StringComparison.OrdinalIgnoreCase)) Directory.CreateDirectory(dirOnly);
                        continue;
                    }
                    string target = Path.GetFullPath(Path.Combine(dir, entry.FullName));
                    if (!target.StartsWith(fullDirPrefix, StringComparison.OrdinalIgnoreCase)) {
                        throw new InvalidDataException("安装包内包含非法路径：" + entry.FullName);
                    }
                    if (File.Exists(target) && ShouldPreserveOnUpgrade(entry.FullName)) {
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                    totalBytes += entry.Length;

                    if (report != null && (done % 15 == 0 || done == total)) {
                        int pct = 12 + (int)(done * 76.0 / total);
                        report(pct, string.Format("正在安装 ({0}/{1})...", done, total));
                    }
                }
            }
        } finally {
            if (sub != null) sub.Dispose();
            if (fs != null) fs.Dispose();
        }

        foreach (string folder in new[] { "Config", "Apps", "Native", "Library", "Notes" })
            Directory.CreateDirectory(Path.Combine(dir, folder));
        File.WriteAllText(Path.Combine(dir, ".blueprint-install"), AppVersion);

        if (writeSystemIntegration) {
            if (report != null) report(92, "正在创建快捷方式与卸载入口...");
            CreateShortcutsAndRegistry(dir, totalBytes);
            if (enableBoot) {
                try {
                    string bpExe = Path.Combine(dir, "Blueprint.exe");
                    if (File.Exists(bpExe)) {
                        using (var p = Process.Start(new ProcessStartInfo(bpExe, "boot") { WorkingDirectory = dir, UseShellExecute = false })) {
                            if (p != null) p.WaitForExit(5000);
                        }
                    }
                } catch { }
            }
        }

        if (launchAfter) {
            if (report != null) report(96, "正在启动 Blueprint...");
            string bpExe = Path.Combine(dir, "Blueprint.exe");
            if (File.Exists(bpExe)) {
                Process.Start(new ProcessStartInfo(bpExe, "start") { WorkingDirectory = dir, UseShellExecute = false });
                Process.Start(new ProcessStartInfo(bpExe) { WorkingDirectory = dir, UseShellExecute = false });
            }
        }
    }

    static void CreateShortcutsAndRegistry(string dir, long totalBytes) {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string center = Path.Combine(dir, "Blueprint.exe");
        string notes = Path.Combine(dir, "BlueNotes.exe");
        string uninst = Path.Combine(dir, "BlueprintUninstall.exe");

        try {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic sc = shell.CreateShortcut(Path.Combine(programs, "Blueprint.lnk"));
            sc.TargetPath = center;
            sc.WorkingDirectory = dir;
            sc.Description = "Blueprint 控制中心";
            sc.Save();

            if (File.Exists(notes)) {
                dynamic ns = shell.CreateShortcut(Path.Combine(programs, "Blueprint Notes.lnk"));
                ns.TargetPath = notes;
                ns.WorkingDirectory = dir;
                ns.Description = "Blueprint 记事与待办";
                ns.Save();
            }
        } catch { }

        try {
            using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegKey)) {
                if (key != null) {
                    key.SetValue("DisplayName", "Blueprint");
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", "Blueprint Desktop");
                    key.SetValue("InstallLocation", dir);
                    key.SetValue("DisplayIcon", center);
                    key.SetValue("UninstallString", "\"" + uninst + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninst + "\" /quiet");
                    key.SetValue("EstimatedSize", (int)Math.Max(1, totalBytes / 1024), RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
        } catch { }
    }
}
