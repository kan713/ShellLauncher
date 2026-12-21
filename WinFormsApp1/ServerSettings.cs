using System.IO;
using System.Text.Json;

namespace WinFormsApp1
{
    /// <summary>
    /// 内蔵マイクラサーバー管理の設定。
    /// 実行ファイルと同じフォルダの settings.json に保存する。
    /// </summary>
    public class ServerSettings
    {
        /// <summary>サーバーjarのフルパス。未設定なら空。</summary>
        public string JarPath { get; set; } = "";

        /// <summary>java実行ファイル。PATH上の java を既定とする。</summary>
        public string JavaPath { get; set; } = "java";

        /// <summary>最小メモリ（MB）。-Xms に使う。</summary>
        public int MinMemoryMb { get; set; } = 1024;

        /// <summary>最大メモリ（MB）。-Xmx に使う。</summary>
        public int MaxMemoryMb { get; set; } = 2048;

        /// <summary>javaへの追加引数（例: -XX:+UseG1GC）。</summary>
        public string ExtraArguments { get; set; } = "";

        /// <summary>サーバーの作業フォルダ。空ならjarのあるフォルダ。</summary>
        public string WorkingDirectory { get; set; } = "";

        /// <summary>クラッシュ時に自動再起動するか。</summary>
        public bool AutoRestart { get; set; } = false;

        /// <summary>バックアップ保存先の初期フォルダ。空なら未指定。</summary>
        public string BackupDirectory { get; set; } = "";

        /// <summary>URLを開くブラウザの実行ファイル。空ならFirefox ESRを自動検出する。</summary>
        public string BrowserPath { get; set; } = "";

        public static string SettingsFilePath =>
            Path.Combine(AppContext.BaseDirectory, "settings.json");

        /// <summary>実際に使う作業フォルダ。未設定ならjarのフォルダ。</summary>
        public string EffectiveWorkingDirectory
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(WorkingDirectory))
                {
                    return WorkingDirectory;
                }

                string? jarDir = string.IsNullOrWhiteSpace(JarPath)
                    ? null
                    : Path.GetDirectoryName(JarPath);
                return jarDir ?? AppContext.BaseDirectory;
            }
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(JarPath) && File.Exists(JarPath);

        public static ServerSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    var settings = JsonSerializer.Deserialize<ServerSettings>(json);
                    if (settings != null)
                    {
                        return settings;
                    }
                }
            }
            catch
            {
                // 壊れた設定ファイルは既定値で起動し、保存時に上書きする
            }

            return new ServerSettings();
        }

        public void Save()
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(SettingsFilePath, json);
        }
    }
}
