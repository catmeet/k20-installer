using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class Program
{
    const string Version = "1.2";
    const string PublicKey = @"<RSAKeyValue><Modulus>wpAF78OlFKNv+xv6wUtoTr6drHJo0JCFT0jNwfHaR4edVSRkRIWDYLcCpnjBopVw5g2BTsAfbXQRSF88oR84HGJkrUXwsSIcdoqSnU6mN7HELWA8eTnYEpT6tuG/PRy8WT7lizVa6zz/uf0lVPGoDexxRYsEtRcOeUWTHWDZJwwUJfMN0oMgT1Bp4zU3e8HjvVLY5qSmQyjIaOuPRMc5+7ts8ezC933JmrPpd2kEgJYnl1MnHX2wpyIjipkn5XTQo4An1A6KwBLoL3q1nOZrMoOkf/yK2aA7JPXndelT5rcdXm1EDioo37JMsOglOLc+f3ieZpOA+8Acp/msqwm6TQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

    static Window Win;
    static string AppDir;
    static string InstallDir = @"C:\Program Files\K20GT-KGLyrics";
    static byte[] PayloadKey;
    static string SavedCode = "";
    static string Machine = "";

    [STAThread]
    static void Main()
    {
        AppDir = AppDomain.CurrentDomain.BaseDirectory;
        var app = new Application();
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;

        string xaml;
        using (var s = typeof(Program).Assembly.GetManifestResourceStream("MainWindow.xaml"))
        using (var r = new StreamReader(s, Encoding.UTF8))
            xaml = r.ReadToEnd();

        Win = (Window)XamlReader.Parse(xaml);

        using (var s = typeof(Program).Assembly.GetManifestResourceStream("device.png"))
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = s;
            bmp.EndInit();
            ((Image)Win.FindName("DeviceImage")).Source = bmp;
        }

        Machine = GetMachineCode();
        ((TextBlock)Win.FindName("MachineCodeText")).Text = "机器码：" + Machine;

        ((Button)Win.FindName("CloseBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) => Win.Close()));
        ((Button)Win.FindName("MinimizeBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) => Win.WindowState = WindowState.Minimized));
        ((Button)Win.FindName("CopyMachineBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) =>
        {
            try { Clipboard.SetText(Machine); SetStatus("机器码已复制"); } catch { }
        }));
        ((Button)Win.FindName("InstallBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler(async (a, b) => await StartInstall()));
        ((Button)Win.FindName("DoneBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) => Win.Close()));
        ((Button)Win.FindName("LaunchKugouBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) => LaunchKugou()));
        ((Button)Win.FindName("DiagBtn")).AddHandler(Button.ClickEvent, new RoutedEventHandler((a, b) => ShowDiag()));

        var header = (FrameworkElement)Win.FindName("Header");
        header.MouseLeftButtonDown += (a, b) => { if (b.ButtonState == MouseButtonState.Pressed) Win.DragMove(); };

        var clock = new System.Windows.Threading.DispatcherTimer();
        clock.Interval = TimeSpan.FromSeconds(1);
        clock.Tick += (a, b) =>
        {
            var now = DateTime.Now;
            var t = Win.FindName("ClockText") as TextBlock; if (t != null) t.Text = now.ToString("HH:mm:ss");
            var d = Win.FindName("ClockDay") as TextBlock; if (d != null) d.Text = now.DayOfWeek.ToString().ToUpper();
            var dt = Win.FindName("ClockDate") as TextBlock; if (dt != null) dt.Text = now.ToString("yyyy-MM-dd");
        };
        clock.Start();
        ApplySavedLicense();
        app.Run(Win);
    }

    static string GetMachineCode()
    {
        string guid = "";
        string vol = "";
        string bios = "";
        try { guid = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", "") as string; } catch { }
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                if (k != null) vol = Convert.ToString(k.GetValue("InstallDate"));
        }
        catch { }
        try
        {
            var psi = new ProcessStartInfo("wmic", "bios get serialnumber") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)) { bios = p.StandardOutput.ReadToEnd(); p.WaitForExit(2000); }
        }
        catch { }
        using (var sha = SHA256.Create())
        {
            var h = sha.ComputeHash(Encoding.UTF8.GetBytes(guid + "|" + vol + "|" + bios.Trim()));
            var hex = BitConverter.ToString(h, 0, 10).Replace("-", "");
            return string.Join("-", Enumerable.Range(0, 5).Select(i => hex.Substring(i * 4, 4)));
        }
    }

    static byte[] B64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
        return Convert.FromBase64String(s);
    }

    static bool VerifyCode(string code)
    {
        try
        {
            var parts = code.Trim().Split('.');
            if (parts.Length < 2) return false;
            var sig = B64Url(parts[0]);
            var wrapped = B64Url(parts[1]);
            if (wrapped.Length != 32) return false;
            using (var rsa = RSA.Create())
            {
                rsa.FromXmlString(PublicKey);
                if (!rsa.VerifyData(Encoding.UTF8.GetBytes(Machine), sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return false;
            }
            using (var sha = SHA256.Create())
            {
                var mask = sha.ComputeHash(Encoding.UTF8.GetBytes(Machine + "K20-PAYLOAD-V1"));
                PayloadKey = new byte[32];
                for (int i = 0; i < 32; i++) PayloadKey[i] = (byte)(wrapped[i] ^ mask[i]);
            }
            SavedCode = code.Trim();
            return true;
        }
        catch { return false; }
    }

    static string LicensePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "K20GT-KGLyrics", "license.dat"); } }

    static string ReadSavedCode()
    {
        try
        {
            if (!File.Exists(LicensePath)) return "";
            var lines = File.ReadAllLines(LicensePath);
            if (lines.Length < 2 || lines[0].Trim() != Machine) return "";
            return lines[1].Trim();
        }
        catch { return ""; }
    }

    static void SaveCode(string code)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LicensePath));
            File.WriteAllText(LicensePath, Machine + "\r\n" + code, new UTF8Encoding(false));
            using (var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\K20GT-KGLyrics"))
            {
                k.SetValue("Machine", Machine);
                k.SetValue("License", code);
            }
        }
        catch { }
    }

    static void ApplySavedLicense()
    {
        string code = ReadSavedCode();
        if (code != "" && VerifyCode(code))
        {
            ((Border)Win.FindName("ActivationCard")).Visibility = Visibility.Collapsed;
            ((TextBlock)Win.FindName("ActivatedHint")).Visibility = Visibility.Visible;
        }
    }

    static void SetStatus(string text)
    {
        var tb = Win.FindName("StatusText") as TextBlock;
        if (tb != null) tb.Text = text;
    }

    static void SetProgress(int percent, string step)
    {
        var stepTb = Win.FindName("StepText") as TextBlock;
        if (stepTb != null) stepTb.Text = step;
        var pct = Win.FindName("PercentText") as TextBlock;
        if (pct != null) pct.Text = percent + "%";
        var fill = Win.FindName("CardBarFill") as Border;
        if (fill != null) fill.Width = 680.0 * percent / 100.0;
    }

    static async Task StartInstall()
    {
        if (PayloadKey == null)
        {
            string code = (Win.FindName("LicenseBox") as TextBox).Text;
            if (!VerifyCode(code))
            {
                SetStatus("激活码无效，请核对机器码后重新输入");
                return;
            }
            SaveCode(code);
        }

        ((Grid)Win.FindName("WelcomeScreen")).Visibility = Visibility.Collapsed;
        ((Grid)Win.FindName("ProgressScreen")).Visibility = Visibility.Visible;
        ((StackPanel)Win.FindName("CardWelcome")).Visibility = Visibility.Collapsed;
        ((StackPanel)Win.FindName("CardProgress")).Visibility = Visibility.Visible;
        SetStatus("正在安装");

        try
        {
            await Task.Run(() => DoInstall());
            ShowDone();
        }
        catch (Exception ex)
        {
            SetStatus("安装失败：" + ex.Message);
        }
    }

    static void DoInstall()
    {
        Ui(() => SetProgress(5, "正在停止旧进程…"));
        StopOld();

        Ui(() => SetProgress(15, "正在解密安装包…"));
        string temp = Path.Combine(Path.GetTempPath(), "k20setup_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        byte[] all = File.ReadAllBytes(Path.Combine(AppDir, "payload.dat"));
        byte[] iv = new byte[16];
        byte[] cipher = new byte[all.Length - 16];
        Array.Copy(all, 0, iv, 0, 16);
        Array.Copy(all, 16, cipher, 0, cipher.Length);
        using (var aes = Aes.Create())
        {
            aes.Key = PayloadKey; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
            byte[] plain = aes.CreateDecryptor().TransformFinalBlock(cipher, 0, cipher.Length);
            string zip = Path.Combine(temp, "payload.zip");
            File.WriteAllBytes(zip, plain);
            ZipFile.ExtractToDirectory(zip, temp);
        }

        Ui(() => SetProgress(40, "正在释放文件…"));
        CopyDir(Path.Combine(temp, "Engine"), Path.Combine(InstallDir, "Engine"));
        CopyDir(Path.Combine(temp, "Bridge"), Path.Combine(InstallDir, "Bridge"));
        CopyFile(Path.Combine(temp, "K20SodaEngineBridge.ps1"), Path.Combine(InstallDir, "K20SodaEngineBridge.ps1"));

        foreach (string f in new[] { "K20LyricsBridgeManager.exe", "run-hidden.vbs", "bridge-hidden.vbs", "watchdog.vbs", "uninstall.ps1", "卸载.exe", "server-config.json" })
        {
            string s = Path.Combine(AppDir, f);
            if (File.Exists(s)) CopyFile(s, Path.Combine(InstallDir, f));
        }

        Ui(() => SetProgress(65, "正在注册计划任务…"));
        RegisterTasks();

        Ui(() => SetProgress(80, "正在写入应用信息…"));
        RegisterAppEntry();

        Ui(() => SetProgress(90, "正在启动歌词服务…"));
        StartServices();

        try { Directory.Delete(temp, true); } catch { }
        Ui(() => SetProgress(100, "安装完成"));
    }

    static void StopOld()
    {
        foreach (string n in new[] { "K20LyricsBridgeManager", "K20LyricsBridge", "K20LyricsEngine", "Metabox-Nexus-PlayerCap" })
            foreach (var p in Process.GetProcessesByName(n)) { try { p.Kill(); p.WaitForExit(1500); } catch { } }
        foreach (var p in Process.GetProcessesByName("powershell"))
        {
            try
            {
                string cl = GetCommandLine(p.Id);
                if (cl != null && cl.IndexOf("K20SodaEngineBridge", StringComparison.OrdinalIgnoreCase) >= 0) p.Kill();
            }
            catch { }
        }
    }

    static string GetCommandLine(int pid)
    {
        try
        {
            var psi = new ProcessStartInfo("wmic", "process where processid=" + pid + " get commandline") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)) return p.StandardOutput.ReadToEnd();
        }
        catch { return null; }
    }

    static void CopyDir(string src, string dst)
    {
        if (!Directory.Exists(src)) return;
        Directory.CreateDirectory(dst);
        foreach (string f in Directory.GetFiles(src)) CopyFile(f, Path.Combine(dst, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
    }

    static void CopyFile(string src, string dst)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        for (int i = 0; i < 15; i++)
        {
            try { File.Copy(src, dst, true); return; }
            catch { StopOld(); System.Threading.Thread.Sleep(500); }
        }
        throw new IOException("文件被占用：" + dst);
    }

    static void RegisterTasks()
    {
        Run("schtasks", "/Create /TN \"K20 Lyrics Engine\" /TR \"wscript.exe \\\"" + Path.Combine(InstallDir, "run-hidden.vbs") + "\\\"\" /SC ONLOGON /RL HIGHEST /F");
        Run("schtasks", "/Create /TN \"K20 Lyrics Bridge\" /TR \"wscript.exe \\\"" + Path.Combine(InstallDir, "bridge-hidden.vbs") + "\\\"\" /SC ONLOGON /RL LIMITED /F");
        Run("schtasks", "/Create /TN \"K20 Lyrics Watchdog\" /TR \"wscript.exe \\\"" + Path.Combine(InstallDir, "watchdog.vbs") + "\\\"\" /SC MINUTE /MO 1 /RL HIGHEST /F");
    }

    static void Run(string exe, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)) p.WaitForExit(10000);
        }
        catch { }
    }

    static void RegisterAppEntry()
    {
        try
        {
            using (var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\K20GT-KGLyrics"))
            {
                k.SetValue("DisplayName", "K20 GT 酷狗歌词适配");
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "K20 GT");
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("DisplayIcon", Path.Combine(InstallDir, "卸载.exe"));
                k.SetValue("UninstallString", "\"" + Path.Combine(InstallDir, "卸载.exe") + "\"");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
        catch { }
    }

    static void StartServices()
    {
        foreach (string t in new[] { "K20 Lyrics Engine", "K20 Lyrics Bridge" })
            Run("schtasks", "/Run /TN \"" + t + "\"");
    }

    static void ShowDone()
    {
        ((Grid)Win.FindName("ProgressScreen")).Visibility = Visibility.Collapsed;
        ((Grid)Win.FindName("DoneScreen")).Visibility = Visibility.Visible;
        ((StackPanel)Win.FindName("CardProgress")).Visibility = Visibility.Collapsed;
        ((StackPanel)Win.FindName("CardDone")).Visibility = Visibility.Visible;
        ((TextBlock)Win.FindName("DonePathText")).Text = "安装位置：" + InstallDir;
        SetStatus("安装完成");
        CheckUpdate();
    }

    static void Ui(Action a) { Win.Dispatcher.Invoke(a); }

    static void ShowDiag()
    {
        var lines = new List<string>();
        lines.Add("系统：" + Environment.OSVersion.VersionString);
        lines.Add("安装目录：" + (Directory.Exists(InstallDir) ? "存在" : "不存在"));
        lines.Add("引擎：" + (Process.GetProcessesByName("K20LyricsEngine").Length > 0 ? "运行" : "未运行"));
        lines.Add("Manager：" + (Process.GetProcessesByName("K20LyricsBridgeManager").Length > 0 ? "运行" : "未运行"));
        MessageBox.Show(string.Join("\n", lines), "K20 GT 诊断");
    }

    static void LaunchKugou()
    {
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\KuGou.exe"))
            {
                string p = k == null ? null : k.GetValue("") as string;
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) Process.Start(p);
            }
        }
        catch { }
    }

    static void CheckUpdate()
    {
        try
        {
            string cfgPath = Path.Combine(AppDir, "server-config.json");
            if (!File.Exists(cfgPath)) return;
            var cfg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(cfgPath));
            string url = cfg.ContainsKey("update") ? Convert.ToString(cfg["update"]) : "";
            if (string.IsNullOrEmpty(url)) return;
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(wc.DownloadString(url));
                string ver = Convert.ToString(data["version"]);
                if (ver == Version) return;
                string notes = data.ContainsKey("notes") ? Convert.ToString(data["notes"]) : "";
                var r = MessageBox.Show("发现新版本 " + ver + "\n\n" + notes + "\n\n是否打开下载页？", "K20 更新", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (r == MessageBoxResult.Yes && data.ContainsKey("url")) Process.Start(Convert.ToString(data["url"]));
            }
        }
        catch { }
    }
}
