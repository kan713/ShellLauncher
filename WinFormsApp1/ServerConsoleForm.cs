namespace WinFormsApp1
{
    /// <summary>
    /// 内蔵マイクラサーバー管理のコンソール画面。
    /// 出力表示・コマンド送信・起動/停止/再起動・状態表示を行う。
    /// 閉じてもサーバーは止まらない。
    /// </summary>
    public class ServerConsoleForm : Form
    {
        private readonly MinecraftServerManager _manager;
        private readonly ServerSettings _settings;
        private readonly TextBox _consoleBox = new TextBox();
        private readonly TextBox _commandBox = new TextBox();
        private readonly Label _statusLabel = new Label();
        private readonly Button _startButton = new Button();
        private readonly Button _stopButton = new Button();
        private readonly Button _restartButton = new Button();
        private readonly System.Windows.Forms.Timer _statusTimer = new System.Windows.Forms.Timer();
        private ServerTaskManagerForm? _taskManagerForm;

        public ServerConsoleForm(MinecraftServerManager manager, ServerSettings settings)
        {
            _manager = manager;
            _settings = settings;

            Text = "サーバー管理";
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(980, 560);
            MinimumSize = new Size(800, 400);
            StartPosition = FormStartPosition.CenterParent;

            var topPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                Padding = new Padding(12, 8, 12, 8),
                WrapContents = false
            };
            _startButton.Text = "起動";
            _stopButton.Text = "停止";
            _restartButton.Text = "再起動";
            var settingsButton = new Button { Text = "設定" };
            var taskManagerButton = new Button { Text = "タスクマネージャー" };
            foreach (var button in new[] { _startButton, _stopButton, _restartButton, settingsButton, taskManagerButton })
            {
                button.Width = 84;
                button.Height = 32;
                button.Margin = new Padding(0, 0, 8, 0);
            }

            taskManagerButton.Width = 150;

            _statusLabel.AutoSize = true;
            _statusLabel.Margin = new Padding(8, 8, 0, 0);
            _statusLabel.Font = new Font(Font, FontStyle.Bold);

            topPanel.Controls.Add(_startButton);
            topPanel.Controls.Add(_stopButton);
            topPanel.Controls.Add(_restartButton);
            topPanel.Controls.Add(settingsButton);
            topPanel.Controls.Add(taskManagerButton);
            topPanel.Controls.Add(_statusLabel);

            _consoleBox.Multiline = true;
            _consoleBox.ReadOnly = true;
            _consoleBox.ScrollBars = ScrollBars.Vertical;
            _consoleBox.Dock = DockStyle.Fill;
            _consoleBox.Font = new Font("Consolas", 10F);
            _consoleBox.BackColor = Color.Black;
            _consoleBox.ForeColor = Color.WhiteSmoke;
            _consoleBox.WordWrap = false;

            var bottomPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                ColumnCount = 2,
                Padding = new Padding(12, 8, 12, 12)
            };
            bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
            _commandBox.Dock = DockStyle.Fill;
            var sendButton = new Button { Text = "送信", Dock = DockStyle.Fill };
            bottomPanel.Controls.Add(_commandBox, 0, 0);
            bottomPanel.Controls.Add(sendButton, 1, 0);

            Controls.Add(_consoleBox);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            _startButton.Click += (_, _) => StartServer();
            _stopButton.Click += async (_, _) => await StopServerAsync();
            _restartButton.Click += async (_, _) => await RestartServerAsync();
            settingsButton.Click += (_, _) => OpenSettings();
            taskManagerButton.Click += (_, _) => OpenTaskManager();
            sendButton.Click += (_, _) => SendCommand();
            _commandBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    SendCommand();
                }
            };

            _manager.OutputReceived += OnOutputReceived;
            _manager.StateChanged += OnStateChanged;
            FormClosed += (_, _) =>
            {
                _manager.OutputReceived -= OnOutputReceived;
                _manager.StateChanged -= OnStateChanged;
                _statusTimer.Stop();
                _statusTimer.Dispose();
            };

            foreach (string line in _manager.GetLogSnapshot())
            {
                AppendLine(line);
            }

            _statusTimer.Interval = 1000;
            _statusTimer.Tick += (_, _) => UpdateStatus();
            _statusTimer.Start();
            UpdateStatus();

            if (!_settings.IsConfigured)
            {
                AppendLine("[ShellLauncher] サーバーjarが未設定です。「設定」からjarを選択してください。");
            }
        }

        private void StartServer()
        {
            if (!_settings.IsConfigured)
            {
                var result = MessageBox.Show(this,
                    "サーバーjarが未設定です。設定画面を開きますか？",
                    "サーバー管理", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (result == DialogResult.Yes)
                {
                    OpenSettings();
                }

                return;
            }

            try
            {
                _manager.Start(_settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "サーバーの起動に失敗しました。javaがインストールされているか確認してください。\n" + ex.Message,
                    "サーバー管理", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            UpdateStatus();
        }

        private async Task StopServerAsync()
        {
            _stopButton.Enabled = false;
            try
            {
                await _manager.StopAsync();
            }
            finally
            {
                UpdateStatus();
            }
        }

        private async Task RestartServerAsync()
        {
            _restartButton.Enabled = false;
            try
            {
                await _manager.RestartAsync(_settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "サーバーの再起動に失敗しました: " + ex.Message,
                    "サーバー管理", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UpdateStatus();
            }
        }

        private void OpenTaskManager()
        {
            if (_taskManagerForm == null || _taskManagerForm.IsDisposed)
            {
                _taskManagerForm = new ServerTaskManagerForm(_manager, _settings);
                _taskManagerForm.Show(this);
            }
            else
            {
                _taskManagerForm.Activate();
            }
        }

        private void OpenSettings()
        {
            using var form = new ServerSettingsForm(_settings);
            form.ShowDialog(this);
            UpdateStatus();
        }

        private void SendCommand()
        {
            string command = _commandBox.Text.Trim();
            if (command.Length == 0)
            {
                return;
            }

            try
            {
                _manager.SendCommand(command);
                _commandBox.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message,
                    "サーバー管理", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnOutputReceived(string line)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(() => AppendLine(line));
            }
            else
            {
                AppendLine(line);
            }
        }

        private void OnStateChanged()
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(UpdateStatus);
            }
            else
            {
                UpdateStatus();
            }
        }

        private void AppendLine(string line)
        {
            _consoleBox.AppendText(line + Environment.NewLine);
            // 長時間運用で際限なく増えないよう上限を設ける
            if (_consoleBox.TextLength > 512 * 1024)
            {
                _consoleBox.Text = _consoleBox.Text.Substring(_consoleBox.TextLength / 2);
                _consoleBox.SelectionStart = _consoleBox.TextLength;
                _consoleBox.ScrollToCaret();
            }
        }

        private void UpdateStatus()
        {
            bool running = _manager.IsRunning;
            _startButton.Enabled = !running;
            _stopButton.Enabled = running;
            _restartButton.Enabled = running;

            if (running)
            {
                TimeSpan uptime = _manager.Uptime;
                double memoryMb = _manager.WorkingSetBytes / 1024.0 / 1024.0;
                _statusLabel.Text =
                    $"起動中 / 稼働 {uptime:hh\\:mm\\:ss} / メモリ {memoryMb:F0} MB";
            }
            else
            {
                _statusLabel.Text = _settings.IsConfigured ? "停止中" : "停止中（jar未設定）";
            }
        }
    }
}
