// 小偷模拟器·随时存档 —— 一键安装程序
// 编译：build-installer.ps1 调用系统自带 csc.exe，把 payload.zip 作为资源嵌入，生成单文件 EXE。
// 目标框架：.NET Framework 4.x（Windows 7 SP1 及以上自带/易装），C# 5 语法。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("小偷模拟器 · 随时存档 一键安装")]
[assembly: AssemblyDescription("为 Thief Simulator 1 安装 BepInEx 5.4.23.6 + 随时存档插件")]
[assembly: AssemblyProduct("ThiefSaveAnywhere 安装程序")]
[assembly: AssemblyCompany("ThiefSaveAnywhere")]
[assembly: AssemblyCopyright("插件 v1.2.0 / BepInEx 5.4.23.6 (LGPL-2.1)")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace ThiefSaveAnywhereInstaller
{
    internal static class Core
    {
        public const string PayloadResource = "payload.zip";
        public const string GameExeName = "thief.exe";
        public const string AppId = "704850"; // Steam AppID: Thief Simulator

        public static readonly string[] RequiredFiles = new string[]
        {
            "winhttp.dll",
            "doorstop_config.ini",
            ".doorstop_version",
            @"BepInEx\core\BepInEx.dll",
            @"BepInEx\core\0Harmony.dll",
            @"BepInEx\plugins\ThiefSaveAnywhere\ThiefSaveAnywhere.dll"
        };

        // ---------------------------------------------------------------- 目录判定

        public static bool IsGameDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            try
            {
                return File.Exists(Path.Combine(dir, GameExeName))
                    && File.Exists(Path.Combine(dir, @"thief_Data\Managed\Assembly-CSharp.dll"));
            }
            catch { return false; }
        }

        // ---------------------------------------------------------------- Steam 库定位

        public static List<string> GetSteamLibraries()
        {
            List<string> libs = new List<string>();
            string steamPath = null;

            string[] keys = new string[]
            {
                @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"
            };
            foreach (string key in keys)
            {
                try
                {
                    object v = Registry.GetValue(key, "SteamPath", null);
                    if (v is string && Directory.Exists((string)v))
                    {
                        steamPath = ((string)v).Replace('/', '\\');
                        break;
                    }
                }
                catch { }
            }
            if (steamPath == null) return libs;

            AddUnique(libs, steamPath);

            string vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                try
                {
                    string text = File.ReadAllText(vdf);
                    MatchCollection ms = Regex.Matches(text, "\"([^\"]+)\"\\s+\"([^\"]*)\"");
                    foreach (Match m in ms)
                    {
                        string k = m.Groups[1].Value;
                        string val = m.Groups[2].Value.Replace("\\\\", "\\");
                        bool isPathKey = string.Equals(k, "path", StringComparison.OrdinalIgnoreCase);
                        bool isIndexKey = Regex.IsMatch(k, "^[0-9]+$");
                        if ((isPathKey || isIndexKey) && Directory.Exists(val)) AddUnique(libs, val);
                    }
                }
                catch { }
            }
            return libs;
        }

        static void AddUnique(List<string> list, string s)
        {
            string norm = s.TrimEnd('\\').ToLowerInvariant();
            foreach (string x in list)
                if (x.TrimEnd('\\').ToLowerInvariant() == norm) return;
            list.Add(s);
        }

        static string ReadInstallDir(string library, string appId)
        {
            string acf = Path.Combine(library, @"steamapps\appmanifest_" + appId + ".acf");
            if (!File.Exists(acf)) return null;
            try
            {
                string text = File.ReadAllText(acf);
                Match m = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value.Replace("\\\\", "\\");
            }
            catch { }
            return null;
        }

        // ---------------------------------------------------------------- 路径大小写规范化

        // 注册表里的 SteamPath 是全小写的，转成磁盘上的真实大小写，显示更清楚
        public static string RealPath(string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string root = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(root)) return full;
                string[] parts = full.Substring(root.Length)
                    .Split(new char[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                string cur = root;
                foreach (string part in parts)
                {
                    string[] dirs;
                    try { dirs = Directory.GetDirectories(cur); }
                    catch { return full; }
                    string found = null;
                    foreach (string d in dirs)
                    {
                        if (string.Equals(Path.GetFileName(d), part, StringComparison.OrdinalIgnoreCase))
                        {
                            found = d;
                            break;
                        }
                    }
                    if (found == null) return full;
                    cur = found;
                }
                return cur;
            }
            catch { return path; }
        }

        // ---------------------------------------------------------------- 主定位逻辑

        public static string FindGameDir()
        {
            List<string> libs = GetSteamLibraries();
            foreach (string lib in libs)
            {
                string installDir = ReadInstallDir(lib, AppId);
                if (installDir != null)
                {
                    string cand = Path.Combine(lib, @"steamapps\common\" + installDir);
                    if (IsGameDir(cand)) return RealPath(cand);
                }
                string byName = Path.Combine(lib, @"steamapps\common\Thief Simulator");
                if (IsGameDir(byName)) return RealPath(byName);
            }
            string scanned = ScanDrives();
            if (scanned != null) return RealPath(scanned);
            return null;
        }

        // 兜底：在固定磁盘上浅层扫描名字像「Thief Simulator」的目录
        static string ScanDrives()
        {
            string[] skip = new string[]
            {
                "windows", "windows.old", "programdata", "$recycle.bin", "system volume information",
                "appdata", "application data", "node_modules", ".git", "recovery", "perflogs",
                "msocache", "config.msi", "temp", "tmp"
            };
            List<string> roots = new List<string>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try { if (d.DriveType == DriveType.Fixed && d.IsReady) roots.Add(d.RootDirectory.FullName); }
                    catch { }
                }
            }
            catch { }

            foreach (string root in roots)
            {
                Queue<KeyValuePair<string, int>> q = new Queue<KeyValuePair<string, int>>();
                q.Enqueue(new KeyValuePair<string, int>(root, 0));
                int visited = 0;
                while (q.Count > 0 && visited < 4000)
                {
                    KeyValuePair<string, int> cur = q.Dequeue();
                    visited++;
                    string[] subs;
                    try { subs = Directory.GetDirectories(cur.Key); }
                    catch { continue; }
                    foreach (string sub in subs)
                    {
                        string name = Path.GetFileName(sub);
                        if (string.IsNullOrEmpty(name)) continue;
                        bool skipIt = false;
                        foreach (string s in skip)
                            if (string.Equals(name, s, StringComparison.OrdinalIgnoreCase)) { skipIt = true; break; }
                        if (skipIt) continue;

                        if (IsGameDir(sub)) return sub;
                        if (name.IndexOf("Thief Simulator", StringComparison.OrdinalIgnoreCase) >= 0 && IsGameDir(sub))
                            return sub;

                        if (cur.Value < 4) q.Enqueue(new KeyValuePair<string, int>(sub, cur.Value + 1));
                    }
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- 安装

        public static void Install(string gameDir, Action<string> log)
        {
            if (!IsGameDir(gameDir))
                throw new Exception("这个文件夹不像是小偷模拟器的安装目录。\r\n\r\n需要包含 thief.exe 和 thief_Data\\Managed\\Assembly-CSharp.dll。\r\n请选择游戏根目录（不是 thief_Data 之类子目录）。");

            if (Process.GetProcessesByName("thief").Length > 0)
                throw new Exception("游戏正在运行，请先完全退出游戏（包括暂停菜单里的“退出游戏”），然后再安装。");

            string bep = Path.Combine(gameDir, "BepInEx");
            if (Directory.Exists(bep))
            {
                string bak = Path.Combine(gameDir, "BepInEx.old-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                log("检测到旧的 BepInEx，先改名备份： " + Path.GetFileName(bak));
                Directory.Move(bep, bak);
            }

            // 直接从嵌入的资源内存里解压，不落临时文件（有些环境 %TEMP% 不可写）
            Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResource);
            if (res == null)
                throw new Exception("安装包不完整：找不到内置的插件数据（payload.zip）。请重新下载安装包。");

            int count = 0;
            try
            {
                using (res)
                using (MemoryStream mem = new MemoryStream())
                {
                    byte[] buf = new byte[81920];
                    int n;
                    while ((n = res.Read(buf, 0, buf.Length)) > 0) mem.Write(buf, 0, n);
                    mem.Position = 0;

                    using (ZipArchive zip = new ZipArchive(mem, ZipArchiveMode.Read))
                    {
                        foreach (ZipArchiveEntry e in zip.Entries)
                        {
                            string rel = e.FullName.Replace('/', Path.DirectorySeparatorChar);
                            string target = Path.Combine(gameDir, rel);
                            if (string.IsNullOrEmpty(e.Name)) { Directory.CreateDirectory(target); continue; }
                            string parent = Path.GetDirectoryName(target);
                            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                            e.ExtractToFile(target, true);
                            count++;
                            if (count <= 6) log("写入 " + rel);
                            else if (count == 7) log("…（其余 " + (zip.Entries.Count - 6) + " 个文件继续写入）");
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                throw new Exception("没有权限写入游戏目录：" + gameDir +
                    "\r\n\r\n如果游戏装在 C:\\Program Files (x86)\\Steam 这类受保护目录，" +
                    "请右键本安装程序 →「以管理员身份运行」再试。");
            }

            List<string> missing = new List<string>();
            foreach (string f in RequiredFiles)
                if (!File.Exists(Path.Combine(gameDir, f))) missing.Add(f);
            if (missing.Count > 0)
                throw new Exception("安装不完整，以下文件没有写成功：\r\n" + string.Join("\r\n", missing.ToArray()));

            log("已写入 " + count + " 个文件，关键文件校验通过。");
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly TextBox _log = new TextBox();
        private readonly TextBox _path = new TextBox();
        private readonly Button _install = new Button();
        private readonly Button _browse = new Button();
        private readonly Button _launch = new Button();
        private readonly Label _hint = new Label();

        public MainForm()
        {
            Text = "小偷模拟器 · 随时存档 一键安装";
            Font = new Font("Microsoft YaHei UI", 9f);
            ClientSize = new Size(660, 430);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.White;

            Label title = new Label();
            title.Text = "小偷模拟器（Thief Simulator 1）· 随时存档插件 v1.2.0";
            title.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(18, 16);
            title.ForeColor = Color.FromArgb(31, 41, 55);
            Controls.Add(title);

            Label sub = new Label();
            sub.Text = "游戏内按 ; （分号）随时存档，读档用暂停菜单的 Load Checkpoint。";
            sub.AutoSize = true;
            sub.Location = new Point(20, 48);
            sub.ForeColor = Color.FromArgb(75, 85, 99);
            Controls.Add(sub);

            Label l1 = new Label();
            l1.Text = "游戏安装目录：";
            l1.AutoSize = true;
            l1.Location = new Point(20, 84);
            Controls.Add(l1);

            _path.Location = new Point(120, 81);
            _path.Size = new Size(430, 25);
            _path.ReadOnly = true;
            Controls.Add(_path);

            _browse.Text = "浏览…";
            _browse.Location = new Point(558, 80);
            _browse.Size = new Size(84, 27);
            _browse.Click += delegate { Browse(); };
            Controls.Add(_browse);

            _install.Text = "开始安装";
            _install.Location = new Point(20, 120);
            _install.Size = new Size(120, 34);
            _install.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _install.Click += delegate { DoInstall(); };
            Controls.Add(_install);

            _launch.Text = "启动游戏";
            _launch.Location = new Point(152, 120);
            _launch.Size = new Size(100, 34);
            _launch.Enabled = false;
            _launch.Click += delegate { DoLaunch(); };
            Controls.Add(_launch);

            _hint.Text = "";
            _hint.AutoSize = false;
            _hint.Location = new Point(264, 122);
            _hint.Size = new Size(380, 30);
            _hint.ForeColor = Color.FromArgb(22, 101, 52);
            Controls.Add(_hint);

            _log.Multiline = true;
            _log.ReadOnly = true;
            _log.ScrollBars = ScrollBars.Vertical;
            _log.Location = new Point(20, 168);
            _log.Size = new Size(622, 210);
            _log.BackColor = Color.FromArgb(250, 250, 250);
            _log.Font = new Font("Consolas", 8.75f);
            Controls.Add(_log);

            Label foot = new Label();
            foot.Text = "卸载：删除游戏目录里的 winhttp.dll、doorstop_config.ini、.doorstop_version、changelog.txt 和 BepInEx 文件夹即可，不影响存档。";
            foot.AutoSize = false;
            foot.Location = new Point(20, 386);
            foot.Size = new Size(622, 36);
            foot.ForeColor = Color.FromArgb(120, 120, 120);
            Controls.Add(foot);

            Load += delegate { Detect(); };
        }

        private void Append(string s)
        {
            _log.AppendText(s + Environment.NewLine);
        }

        private void Detect()
        {
            Append("正在查找 Steam 版小偷模拟器…");
            string dir = null;
            try { dir = Core.FindGameDir(); }
            catch (Exception ex) { Append("查找出错：" + ex.Message); }

            if (dir != null)
            {
                _path.Text = Core.RealPath(dir);
                _path.SelectionStart = _path.Text.Length;
                Append("已找到：" + _path.Text);
                Append("确认无误后点「开始安装」。");
                if (Process.GetProcessesByName("thief").Length > 0)
                    Append("⚠ 游戏正在运行，安装前请先退出游戏。");
            }
            else
            {
                Append("没有自动找到游戏目录。");
                Append("请点「浏览…」手动选择游戏根目录（里面有 thief.exe 的那个文件夹）。");
                _log.AppendText("常见路径示例：" + Environment.NewLine +
                    @"    D:\SteamLibrary\steamapps\common\Thief Simulator" + Environment.NewLine +
                    @"    C:\Program Files (x86)\Steam\steamapps\common\Thief Simulator" + Environment.NewLine);
            }
        }

        private void Browse()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "选择小偷模拟器的安装目录（包含 thief.exe）";
                d.ShowNewFolderButton = false;
                if (Directory.Exists(_path.Text)) d.SelectedPath = _path.Text;
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    _path.Text = d.SelectedPath;
                    Append("已选择：" + d.SelectedPath);
                    if (!Core.IsGameDir(d.SelectedPath))
                        Append("⚠ 这个目录里没找到 thief.exe，请再确认一下。");
                }
            }
        }

        private void DoInstall()
        {
            string dir = _path.Text.Trim();
            if (dir.Length == 0)
            {
                MessageBox.Show(this, "请先选择游戏安装目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _install.Enabled = false;
            _log.Clear();
            bool ok = false;
            try
            {
                Core.Install(dir, Append);
                Append("");
                Append("安装完成 ✔");
                Append("1) 打开游戏 → 读档进入存档");
                Append("2) 任意时刻按  ;  存档（屏幕会弹绿字提示）");
                Append("3) 读档：暂停菜单 → Load Checkpoint");
                Append("");
                Append("配置文件（改热键/自动存档在这里）：");
                Append(@"   " + Path.Combine(dir, @"BepInEx\config\dsh.thiefsimulator.saveanywhere.cfg"));
                _hint.Text = "安装成功，可以启动了。";
                _launch.Enabled = true;
                
                ok = true;
            }
            catch (UnauthorizedAccessException)
            {
                Append("");
                Append("✘ 没有写入权限。");
                Append("请右键本安装程序 →「以管理员身份运行」，或把游戏装到不需要管理员权限的目录。");
            }
            catch (Exception ex)
            {
                Append("");
                Append("✘ 安装失败：" + ex.Message);
            }
            finally
            {
                if (!ok) { _install.Enabled = true; _hint.Text = "安装未完成。"; }
            }
        }

        private void DoLaunch()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(_path.Text, Core.GameExeName))
                {
                    WorkingDirectory = _path.Text
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "启动失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // 无界面模式： installer.exe /test "<游戏目录>" /log "<日志文件>"
            string testDir = ArgValue(args, "/test");
            if (testDir != null)
            {
                StringBuilder sb = new StringBuilder();
                int code = 0;
                Action<string> log = delegate(string s) { sb.AppendLine(s); };
                try
                {
                    log("游戏目录：" + testDir);
                    Core.Install(testDir, log);
                    log("RESULT=OK");
                }
                catch (Exception ex)
                {
                    log("RESULT=FAIL " + ex.Message);
                    code = 1;
                }
                string logFile = ArgValue(args, "/log");
                if (logFile != null) File.WriteAllText(logFile, sb.ToString(), Encoding.UTF8);
                return code;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static string ArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 0; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length) return args[i + 1];
                    return "";
                }
            }
            return null;
        }
    }
}
