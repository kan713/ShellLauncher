using System.Diagnostics;
using System.Text;

namespace WinFormsApp1
{
    /// <summary>
    /// マイクラサーバー（javaプロセス）の起動・停止・監視を行う内蔵管理。
    /// 外部アプリには依存しない。
    /// </summary>
    public class MinecraftServerManager : IDisposable
    {
        private const int MaxLogLines = 1000;
        private readonly object _lock = new object();
        private readonly List<string> _logLines = new List<string>();
        private Process? _process;
        private bool _stopRequested;
        private bool _disposed;

        /// <summary>コンソール出力1行。UIスレッド以外から呼ばれる。</summary>
        public event Action<string>? OutputReceived;

        /// <summary>起動/停止の状態変化。UIスレッド以外から呼ばれる。</summary>
        public event Action? StateChanged;

        public bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    return _process != null && !_process.HasExited;
                }
            }
        }

        public DateTime? StartedAt { get; private set; }

        public TimeSpan Uptime =>
            IsRunning && StartedAt.HasValue ? DateTime.Now - StartedAt.Value : TimeSpan.Zero;

        /// <summary>サーバープロセスのメモリ使用量（バイト）。停止中は0。</summary>
        public long WorkingSetBytes
        {
            get
            {
                lock (_lock)
                {
                    try
                    {
                        if (_process != null && !_process.HasExited)
                        {
                            _process.Refresh();
                            return _process.WorkingSet64;
                        }
                    }
                    catch
                    {
                        // 終了直後などは0として扱う
                    }

                    return 0;
                }
            }
        }

        /// <summary>サーバープロセスのPID。停止中はnull。</summary>
        public int? ProcessId
        {
            get
            {
                lock (_lock)
                {
                    try
                    {
                        return _process != null && !_process.HasExited ? _process.Id : null;
                    }
                    catch
                    {
                        return null;
                    }
                }
            }
        }

        /// <summary>サーバープロセスのスレッド数。停止中・取得失敗時は0。</summary>
        public int ThreadCount
        {
            get
            {
                lock (_lock)
                {
                    try
                    {
                        if (_process != null && !_process.HasExited)
                        {
                            _process.Refresh();
                            return _process.Threads.Count;
                        }
                    }
                    catch
                    {
                        // 終了直後などは0として扱う
                    }

                    return 0;
                }
            }
        }

        /// <summary>
        /// サーバープロセスの累計CPU時間。停止中・取得失敗時はZero。
        /// CPU使用率は呼び出し側で前回値との差分から求める。
        /// </summary>
        public TimeSpan TotalProcessorTime
        {
            get
            {
                lock (_lock)
                {
                    try
                    {
                        if (_process != null && !_process.HasExited)
                        {
                            _process.Refresh();
                            return _process.TotalProcessorTime;
                        }
                    }
                    catch
                    {
                        // 終了直後などはZeroとして扱う
                    }

                    return TimeSpan.Zero;
                }
            }
        }

        /// <summary>
        /// stopコマンドを送らずにサーバープロセスを強制終了する。
        /// 自動再起動は行わない（意図した終了として扱う）。
        /// ワールドデータが壊れるおそれがあるため、通常はStopAsyncを使うこと。
        /// </summary>
        public void ForceKill()
        {
            Process? process;
            lock (_lock)
            {
                _stopRequested = true;
                process = _process;
            }

            if (process == null || process.HasExited)
            {
                return;
            }

            AppendLog("[ShellLauncher] サーバーを強制終了します。");
            process.Kill(entireProcessTree: true);
        }

        /// <summary>直近のコンソール出力（画面を開き直したときの表示用）。</summary>
        public string[] GetLogSnapshot()
        {
            lock (_lock)
            {
                return _logLines.ToArray();
            }
        }

        public void Start(ServerSettings settings)
        {
            lock (_lock)
            {
                if (IsRunning)
                {
                    return;
                }

                if (!settings.IsConfigured)
                {
                    throw new InvalidOperationException(
                        "サーバーjarが未設定です。サーバー管理画面の設定からjarを選択してください。");
                }

                string workingDirectory = settings.EffectiveWorkingDirectory;
                Directory.CreateDirectory(workingDirectory);

                int minMb = Math.Max(128, settings.MinMemoryMb);
                int maxMb = Math.Max(minMb, settings.MaxMemoryMb);
                string arguments =
                    $"-Xms{minMb}M -Xmx{maxMb}M {settings.ExtraArguments} -jar \"{settings.JarPath}\" nogui";

                var startInfo = new ProcessStartInfo
                {
                    FileName = string.IsNullOrWhiteSpace(settings.JavaPath) ? "java" : settings.JavaPath,
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    StandardInputEncoding = Encoding.UTF8
                };

                var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
                process.OutputDataReceived += (_, e) => AppendLog(e.Data);
                process.ErrorDataReceived += (_, e) => AppendLog(e.Data);
                process.Exited += (_, _) => OnProcessExited(settings);

                _stopRequested = false;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _process = process;
                StartedAt = DateTime.Now;
            }

            AppendLog("[ShellLauncher] サーバーを起動しました。");
            StateChanged?.Invoke();
        }

        /// <summary>stopコマンドを送って正常終了を待つ。時間内に終わらなければ強制終了。</summary>
        public async Task StopAsync(int timeoutSeconds = 60)
        {
            Process? process;
            lock (_lock)
            {
                _stopRequested = true;
                process = _process;
            }

            if (process == null || process.HasExited)
            {
                return;
            }

            AppendLog("[ShellLauncher] サーバーを停止します（stopコマンド送信）。");
            try
            {
                await process.StandardInput.WriteLineAsync("stop");
                await process.StandardInput.FlushAsync();
            }
            catch
            {
                // 入力が閉じている場合は下の待機・強制終了に任せる
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                AppendLog("[ShellLauncher] 停止が時間内に終わらないため強制終了します。");
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // 既に終了している場合などは無視
                }
            }
        }

        public async Task RestartAsync(ServerSettings settings)
        {
            await StopAsync();
            Start(settings);
        }

        public void SendCommand(string command)
        {
            lock (_lock)
            {
                if (_process == null || _process.HasExited)
                {
                    throw new InvalidOperationException("サーバーは起動していません。");
                }

                _process.StandardInput.WriteLine(command);
                _process.StandardInput.Flush();
            }

            AppendLog("> " + command);
        }

        private void OnProcessExited(ServerSettings settings)
        {
            int exitCode = -1;
            bool restart;
            lock (_lock)
            {
                try
                {
                    exitCode = _process?.ExitCode ?? -1;
                }
                catch
                {
                    // 取得できない場合は-1のまま
                }

                restart = settings.AutoRestart && !_stopRequested && !_disposed;
                _process?.Dispose();
                _process = null;
                StartedAt = null;
            }

            AppendLog($"[ShellLauncher] サーバーが終了しました（終了コード {exitCode}）。");
            StateChanged?.Invoke();

            if (restart)
            {
                AppendLog("[ShellLauncher] 自動再起動が有効なため、5秒後に再起動します。");
                _ = Task.Run(async () =>
                {
                    await Task.Delay(TimeSpan.FromSeconds(5));
                    if (!_disposed && !IsRunning)
                    {
                        try
                        {
                            Start(settings);
                        }
                        catch (Exception ex)
                        {
                            AppendLog("[ShellLauncher] 自動再起動に失敗しました: " + ex.Message);
                            StateChanged?.Invoke();
                        }
                    }
                });
            }
        }

        private void AppendLog(string? line)
        {
            if (line == null)
            {
                return;
            }

            lock (_lock)
            {
                _logLines.Add(line);
                if (_logLines.Count > MaxLogLines)
                {
                    _logLines.RemoveRange(0, _logLines.Count - MaxLogLines);
                }
            }

            OutputReceived?.Invoke(line);
        }

        public void Dispose()
        {
            _disposed = true;
            lock (_lock)
            {
                _process?.Dispose();
                _process = null;
            }
        }
    }
}
