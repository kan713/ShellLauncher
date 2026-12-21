namespace WinFormsApp1
{
    /// <summary>
    /// Minecraftサーバー（javaプロセス）専用のタスクマネージャー画面。
    /// PID・CPU使用率・メモリ・スレッド数・稼働時間を1秒ごとに更新し、
    /// 再起動と強制終了を行える。閉じてもサーバーは止まらない。
    /// </summary>
    public class ServerTaskManagerForm : Form
    {
        private readonly MinecraftServerManager _manager;
        private readonly ServerSettings _settings;
        private readonly Label _stateValue = new Label();
        private readonly Label _pidValue = new Label();
        private readonly Label _cpuValue = new Label();
        private readonly ProgressBar _cpuBar = new ProgressBar();
        private readonly Label _memoryValue = new Label();
        private readonly Label _threadValue = new Label();
        private readonly Label _uptimeValue = new Label();
        private readonly Label _startedAtValue = new Label();
        private readonly Button _restartButton = new Button();
        private readonly Button _forceKillButton = new Button();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();

        // CPU使用率の差分計算用（前回サンプル）
        private int? _lastProcessId;
        private TimeSpan _lastCpuTime;
        private DateTime _lastSampleAt;

        public ServerTaskManagerForm(MinecraftServerManager manager, ServerSettings settings)
        {
            _manager = manager;
            _settings = settings;

            Text = "サーバー タスクマネージャー";
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(520, 380);
            MinimumSize = new Size(440, 340);
            StartPosition = FormStartPosition.CenterParent;

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 7,
                Padding = new Padding(16, 12, 16, 8)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < table.RowCount; i++)
            {
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / table.RowCount));
            }

            AddRow(table, 0, "状態", _stateValue);
            AddRow(table, 1, "PID", _pidValue);
            AddRow(table, 2, "CPU使用率", _cpuValue);
            AddRow(table, 3, "メモリ", _memoryValue);
            AddRow(table, 4, "スレッド数", _threadValue);
            AddRow(table, 5, "稼働時間", _uptimeValue);
            AddRow(table, 6, "起動時刻", _startedAtValue);

            _stateValue.Font = new Font(Font, FontStyle.Bold);

            // CPUバーはCPU使用率の値ラベルの下に重ねず、値セル内に縦積みする
            _cpuBar.Minimum = 0;
            _cpuBar.Maximum = 100;
            _cpuBar.Height = 12;
            _cpuValue.Height = 20;
            _cpuBar.Dock = DockStyle.Bottom;
            var cpuCell = new Panel { Dock = DockStyle.Fill };
            _cpuValue.Dock = DockStyle.Top;
            cpuCell.Controls.Add(_cpuBar);
            cpuCell.Controls.Add(_cpuValue);
            table.Controls.Remove(_cpuValue);
            table.Controls.Add(cpuCell, 1, 2);

            var bottomPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                Padding = new Padding(16, 8, 16, 12),
                WrapContents = false
            };
            _restartButton.Text = "再起動";
            _forceKillButton.Text = "強制終了";
            var closeButton = new Button { Text = "閉じる" };
            foreach (var button in new[] { _restartButton, _forceKillButton, closeButton })
            {
                button.Width = 110;
                button.Height = 36;
                button.Margin = new Padding(0, 0, 8, 0);
            }

            bottomPanel.Controls.Add(_restartButton);
            bottomPanel.Controls.Add(_forceKillButton);
            bottomPanel.Controls.Add(closeButton);

            Controls.Add(table);
            Controls.Add(bottomPanel);

            _restartButton.Click += async (_, _) => await RestartAsync();
            _forceKillButton.Click += (_, _) => ForceKill();
            closeButton.Click += (_, _) => Close();

            _manager.StateChanged += OnStateChanged;
            FormClosed += (_, _) =>
            {
                _manager.StateChanged -= OnStateChanged;
                _timer.Stop();
                _timer.Dispose();
            };

            _timer.Interval = 1000;
            _timer.Tick += (_, _) => UpdateValues();
            _timer.Start();
            UpdateValues();
        }

        private static void AddRow(TableLayoutPanel table, int row, string caption, Label value)
        {
            var captionLabel = new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            value.Dock = DockStyle.Fill;
            value.TextAlign = ContentAlignment.MiddleLeft;
            table.Controls.Add(captionLabel, 0, row);
            table.Controls.Add(value, 1, row);
        }

        private void UpdateValues()
        {
            bool running = _manager.IsRunning;
            int? pid = _manager.ProcessId;
            _forceKillButton.Enabled = running;

            if (!running || pid == null)
            {
                _lastProcessId = null;
                _stateValue.Text = _settings.IsConfigured ? "停止中" : "停止中（jar未設定）";
                _pidValue.Text = "-";
                _cpuValue.Text = "-";
                _cpuBar.Value = 0;
                _memoryValue.Text = "-";
                _threadValue.Text = "-";
                _uptimeValue.Text = "-";
                _startedAtValue.Text = "-";
                return;
            }

            _stateValue.Text = "起動中";
            _pidValue.Text = pid.Value.ToString();

            // CPU使用率 = 累計CPU時間の差分 / 経過時間 / 論理コア数
            TimeSpan cpuTime = _manager.TotalProcessorTime;
            DateTime now = DateTime.Now;
            if (_lastProcessId == pid && cpuTime >= _lastCpuTime)
            {
                double elapsedSeconds = (now - _lastSampleAt).TotalSeconds;
                if (elapsedSeconds > 0.1)
                {
                    double percent = (cpuTime - _lastCpuTime).TotalSeconds
                        / elapsedSeconds
                        / Math.Max(1, Environment.ProcessorCount)
                        * 100.0;
                    percent = Math.Clamp(percent, 0, 100);
                    _cpuValue.Text = $"{percent:F1} %";
                    _cpuBar.Value = (int)Math.Round(percent);
                }
            }
            else
            {
                // 起動直後・プロセスが入れ替わった直後は次回サンプルから表示する
                _cpuValue.Text = "計測中…";
                _cpuBar.Value = 0;
            }

            _lastProcessId = pid;
            _lastCpuTime = cpuTime;
            _lastSampleAt = now;

            double memoryMb = _manager.WorkingSetBytes / 1024.0 / 1024.0;
            _memoryValue.Text = memoryMb >= 1024
                ? $"{memoryMb / 1024.0:F2} GB（{memoryMb:F0} MB）"
                : $"{memoryMb:F0} MB";
            _threadValue.Text = _manager.ThreadCount.ToString();

            TimeSpan uptime = _manager.Uptime;
            _uptimeValue.Text =
                $"{(int)uptime.TotalHours:00}:{uptime.Minutes:00}:{uptime.Seconds:00}";
            _startedAtValue.Text = _manager.StartedAt?.ToString("yyyy/MM/dd HH:mm:ss") ?? "-";
        }

        private async Task RestartAsync()
        {
            bool running = _manager.IsRunning;
            string message = running
                ? "サーバーを再起動しますか？\nstopコマンドで正常終了してから起動し直します。"
                : "サーバーは停止中です。起動しますか？";
            var result = MessageBox.Show(this, message,
                "サーバー タスクマネージャー",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
            {
                return;
            }

            _restartButton.Enabled = false;
            _forceKillButton.Enabled = false;
            try
            {
                if (running)
                {
                    await _manager.RestartAsync(_settings);
                }
                else
                {
                    _manager.Start(_settings);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "サーバーの再起動に失敗しました: " + ex.Message,
                    "サーバー タスクマネージャー",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _restartButton.Enabled = true;
                UpdateValues();
            }
        }

        private void ForceKill()
        {
            if (!_manager.IsRunning)
            {
                return;
            }

            var result = MessageBox.Show(this,
                "サーバープロセスを強制終了しますか？\n\n" +
                "stopコマンドを送らずに即座に終了するため、ワールドデータの保存が" +
                "行われず、データが壊れるおそれがあります。\n" +
                "通常はサーバー管理画面の「停止」または「再起動」を使ってください。",
                "サーバー タスクマネージャー",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
            {
                return;
            }

            try
            {
                _manager.ForceKill();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "強制終了に失敗しました: " + ex.Message,
                    "サーバー タスクマネージャー",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            UpdateValues();
        }

        private void OnStateChanged()
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(UpdateValues);
            }
            else
            {
                UpdateValues();
            }
        }
    }
}
