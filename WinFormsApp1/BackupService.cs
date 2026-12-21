using System.IO.Compression;

namespace WinFormsApp1
{
    /// <summary>
    /// System.IO.Compressionによる内蔵バックアップ。7-Zip等の外部アプリは不要。
    /// </summary>
    public static class BackupService
    {
        public record BackupResult(string ZipPath, int FileCount, int SkippedCount);

        /// <summary>
        /// sourceDirectory配下をzipPathへ圧縮する。
        /// サーバー実行中でも読めるよう共有読み取りで開き、
        /// ロックされて読めないファイルはスキップして件数を返す。
        /// </summary>
        public static async Task<BackupResult> CreateBackupAsync(string sourceDirectory, string zipPath)
        {
            return await Task.Run(() => CreateBackup(sourceDirectory, zipPath));
        }

        private static BackupResult CreateBackup(string sourceDirectory, string zipPath)
        {
            string sourceFullPath = Path.GetFullPath(sourceDirectory);
            string zipFullPath = Path.GetFullPath(zipPath);

            string? zipDirectory = Path.GetDirectoryName(zipFullPath);
            if (!string.IsNullOrEmpty(zipDirectory))
            {
                Directory.CreateDirectory(zipDirectory);
            }

            int fileCount = 0;
            int skippedCount = 0;

            using (var zipStream = new FileStream(zipFullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                foreach (string filePath in Directory.EnumerateFiles(sourceFullPath, "*", SearchOption.AllDirectories))
                {
                    // 保存先zip自体が対象フォルダ内にある場合は含めない
                    if (string.Equals(Path.GetFullPath(filePath), zipFullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string entryName = Path.GetRelativePath(sourceFullPath, filePath)
                        .Replace('\\', '/');

                    try
                    {
                        // サーバーが書き込み中でも開けるよう共有を許可する
                        using var fileStream = new FileStream(
                            filePath,
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.ReadWrite | FileShare.Delete);
                        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                        entry.LastWriteTime = File.GetLastWriteTime(filePath);
                        using var entryStream = entry.Open();
                        fileStream.CopyTo(entryStream);
                        fileCount++;
                    }
                    catch (IOException)
                    {
                        skippedCount++;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        skippedCount++;
                    }
                }
            }

            return new BackupResult(zipFullPath, fileCount, skippedCount);
        }
    }
}
