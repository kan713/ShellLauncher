using System.Diagnostics;
using Microsoft.Win32;

namespace WinFormsApp1
{
    /// <summary>
    /// URLをブラウザで開く。Firefox ESRを優先し、見つからなければ既定のブラウザを使う。
    /// 検出順: 設定のBrowserPath → Firefox ESRのレジストリ → App Pathsのfirefox.exe
    /// → 通常版Firefoxのレジストリ → 既定のインストール先候補 → 既定のブラウザ。
    /// </summary>
    public static class BrowserLauncher
    {
        public static void OpenUrl(string url, ServerSettings? settings)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new ArgumentException("URLが空です。", nameof(url));
            }

            string? browserPath = ResolveBrowserPath(settings);
            if (browserPath != null)
            {
                try
                {
                    var startInfo = new ProcessStartInfo
                    {
                        FileName = browserPath,
                        UseShellExecute = false
                    };
                    startInfo.ArgumentList.Add(url);
                    Process.Start(startInfo);
                    return;
                }
                catch
                {
                    // 検出したブラウザの起動に失敗した場合は既定のブラウザに任せる
                }
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }

        /// <summary>使うブラウザの実行ファイル。見つからなければnull（既定のブラウザ）。</summary>
        public static string? ResolveBrowserPath(ServerSettings? settings)
        {
            return ExistingPath(settings?.BrowserPath)
                ?? FindFromMozillaRegistry("Mozilla Firefox ESR")
                ?? FindFromAppPaths()
                ?? FindFromMozillaRegistry("Mozilla Firefox")
                ?? FindFromDefaultPaths();
        }

        /// <summary>
        /// HKLM/HKCU の Software\Mozilla\&lt;製品名&gt; から探す。
        /// CurrentVersion の指すバージョンキーの Main\PathToExe を優先し、
        /// 無ければ Main\Install Directory 配下の firefox.exe を使う。
        /// 32ビット版の登録（WOW6432Node）も見るため、レジストリビューを両方試す。
        /// </summary>
        private static string? FindFromMozillaRegistry(string productName)
        {
            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
                        using RegistryKey? productKey =
                            baseKey.OpenSubKey($@"Software\Mozilla\{productName}");
                        if (productKey == null)
                        {
                            continue;
                        }

                        string? currentVersion = productKey.GetValue("CurrentVersion") as string;
                        if (!string.IsNullOrWhiteSpace(currentVersion))
                        {
                            string? path = FindFromVersionKey(productKey, currentVersion.Trim());
                            if (path != null)
                            {
                                return path;
                            }
                        }

                        // CurrentVersionが無い・実体が消えている場合は他のバージョンキーも見る
                        foreach (string subKeyName in productKey.GetSubKeyNames())
                        {
                            if (string.Equals(subKeyName, currentVersion, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            string? path = FindFromVersionKey(productKey, subKeyName);
                            if (path != null)
                            {
                                return path;
                            }
                        }
                    }
                    catch
                    {
                        // 権限等で読めないハイブ／ビューは飛ばして次を試す
                    }
                }
            }

            return null;
        }

        private static string? FindFromVersionKey(RegistryKey productKey, string version)
        {
            using RegistryKey? mainKey = productKey.OpenSubKey($@"{version}\Main");
            if (mainKey == null)
            {
                return null;
            }

            string? pathToExe = ExistingPath(mainKey.GetValue("PathToExe") as string);
            if (pathToExe != null)
            {
                return pathToExe;
            }

            string? installDirectory = CleanPath(mainKey.GetValue("Install Directory") as string);
            return installDirectory == null
                ? null
                : ExistingPath(Path.Combine(installDirectory, "firefox.exe"));
        }

        /// <summary>App Paths に登録された firefox.exe を探す。</summary>
        private static string? FindFromAppPaths()
        {
            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
                        using RegistryKey? appPathKey = baseKey.OpenSubKey(
                            @"Software\Microsoft\Windows\CurrentVersion\App Paths\firefox.exe");
                        string? path = ExistingPath(appPathKey?.GetValue(null) as string);
                        if (path != null)
                        {
                            return path;
                        }
                    }
                    catch
                    {
                        // 権限等で読めないハイブ／ビューは飛ばして次を試す
                    }
                }
            }

            return null;
        }

        /// <summary>既定のインストール先候補（ESR優先、次に通常版）を探す。</summary>
        private static string? FindFromDefaultPaths()
        {
            var candidates = new List<string>();
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            foreach (string folder in new[] { "Mozilla Firefox ESR", "Mozilla Firefox" })
            {
                foreach (string root in new[] { programFiles, programFilesX86 })
                {
                    if (!string.IsNullOrWhiteSpace(root))
                    {
                        candidates.Add(Path.Combine(root, folder, "firefox.exe"));
                    }
                }
            }

            candidates.Add(@"C:\Program Files\Mozilla Firefox ESR\firefox.exe");
            candidates.Add(@"C:\Program Files (x86)\Mozilla Firefox ESR\firefox.exe");
            candidates.Add(@"C:\Program Files\Mozilla Firefox\firefox.exe");
            candidates.Add(@"C:\Program Files (x86)\Mozilla Firefox\firefox.exe");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in candidates)
            {
                if (seen.Add(candidate) && File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>前後の引用符と環境変数を処理したパス。空ならnull。</summary>
        private static string? CleanPath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            return Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        }

        /// <summary>実在するファイルのパスだけを返す。無ければnull。</summary>
        private static string? ExistingPath(string? path)
        {
            string? cleaned = CleanPath(path);
            return cleaned != null && File.Exists(cleaned) ? cleaned : null;
        }
    }
}
