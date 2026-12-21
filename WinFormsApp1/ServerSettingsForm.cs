namespace WinFormsApp1
{
    /// <summary>
    /// 内蔵マイクラサーバー管理の設定画面。
    /// レイアウトはコードで構築し、Anchor/Dockでリサイズ・DPIに追従する。
    /// </summary>
    public class ServerSettingsForm : Form
    {
        private readonly TextBox _jarPathBox = new TextBox();
        private readonly TextBox _javaPathBox = new TextBox();
        private readonly TextBox _workingDirectoryBox = new TextBox();
        private readonly TextBox _backupDirectoryBox = new TextBox();
        private readonly TextBox _browserPathBox = new TextBox();
        private readonly TextBox _extraArgumentsBox = new TextBox();
        private readonly NumericUpDown _minMemoryBox = new NumericUpDown();
        private readonly NumericUpDown _maxMemoryBox = new NumericUpDown();
        private readonly CheckBox _autoRestartBox = new CheckBox();

        public ServerSettings Settings { get; }

        public ServerSettingsForm(ServerSettings settings)
        {
            Settings = settings;

            Text = "サーバー設定";
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(640, 456);
            MinimumSize = new Size(520, 416);
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                Padding = new Padding(16),
                AutoScroll = true
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));

            int row = 0;
            AddPathRow(layout, row++, "サーバーjar", _jarPathBox, BrowseJar);
            AddPathRow(layout, row++, "javaパス", _javaPathBox, BrowseJava);
            AddPathRow(layout, row++, "作業フォルダ", _workingDirectoryBox,
                () => BrowseFolder(_workingDirectoryBox));
            AddPathRow(layout, row++, "バックアップ先", _backupDirectoryBox,
                () => BrowseFolder(_backupDirectoryBox));
            AddPathRow(layout, row++, "ブラウザパス", _browserPathBox, BrowseBrowser);

            AddRow(layout, row++, "最小メモリ (MB)", _minMemoryBox);
            AddRow(layout, row++, "最大メモリ (MB)", _maxMemoryBox);
            AddRow(layout, row++, "追加引数", _extraArgumentsBox);

            _autoRestartBox.Text = "クラッシュ時に自動再起動する";
            _autoRestartBox.AutoSize = true;
            layout.Controls.Add(_autoRestartBox, 1, row);
            layout.SetColumnSpan(_autoRestartBox, 2);
            row++;

            var note = new Label
            {
                Text = "作業フォルダが空の場合はjarのあるフォルダを使います。\nブラウザパスが空の場合はFirefox ESRを自動検出し、無ければ既定のブラウザでURLを開きます。\n設定は実行ファイルと同じフォルダの settings.json に保存されます。初回起動時は作業フォルダの eula.txt でEULAへの同意が必要です。",
                AutoSize = true,
                Dock = DockStyle.Fill
            };
            layout.Controls.Add(note, 0, row);
            layout.SetColumnSpan(note, 3);
            row++;

            var buttonPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 52,
                Padding = new Padding(16, 8, 16, 8)
            };
            var cancelButton = new Button { Text = "キャンセル", Width = 110, Height = 32, DialogResult = DialogResult.Cancel };
            var saveButton = new Button { Text = "保存", Width = 110, Height = 32 };
            saveButton.Click += SaveButton_Click;
            buttonPanel.Controls.Add(cancelButton);
            buttonPanel.Controls.Add(saveButton);

            Controls.Add(layout);
            Controls.Add(buttonPanel);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            _jarPathBox.Text = settings.JarPath;
            _javaPathBox.Text = settings.JavaPath;
            _workingDirectoryBox.Text = settings.WorkingDirectory;
            _backupDirectoryBox.Text = settings.BackupDirectory;
            _browserPathBox.Text = settings.BrowserPath ?? "";
            _extraArgumentsBox.Text = settings.ExtraArguments;
            _minMemoryBox.Minimum = 128;
            _minMemoryBox.Maximum = 1048576;
            _minMemoryBox.Increment = 256;
            _minMemoryBox.Value = Math.Clamp(settings.MinMemoryMb, 128, 1048576);
            _maxMemoryBox.Minimum = 128;
            _maxMemoryBox.Maximum = 1048576;
            _maxMemoryBox.Increment = 256;
            _maxMemoryBox.Value = Math.Clamp(settings.MaxMemoryMb, 128, 1048576);
            _autoRestartBox.Checked = settings.AutoRestart;
        }

        private static void AddRow(TableLayoutPanel layout, int row, string labelText, Control input)
        {
            var label = new Label
            {
                Text = labelText,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false
            };
            input.Dock = DockStyle.Fill;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(input, 1, row);
            layout.SetColumnSpan(input, 2);
        }

        private static void AddPathRow(TableLayoutPanel layout, int row, string labelText, TextBox input, Action browse)
        {
            var label = new Label
            {
                Text = labelText,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false
            };
            input.Dock = DockStyle.Fill;
            var browseButton = new Button { Text = "参照...", Dock = DockStyle.Fill };
            browseButton.Click += (_, _) => browse();

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(input, 1, row);
            layout.Controls.Add(browseButton, 2, row);
        }

        private void BrowseJar()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "サーバーjarを選択してください",
                Filter = "サーバーjar (*.jar)|*.jar|すべてのファイル (*.*)|*.*"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _jarPathBox.Text = dialog.FileName;
                if (string.IsNullOrWhiteSpace(_workingDirectoryBox.Text))
                {
                    _workingDirectoryBox.Text = Path.GetDirectoryName(dialog.FileName) ?? "";
                }
            }
        }

        private void BrowseJava()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "java.exeを選択してください（通常は java のままで可）",
                Filter = "java実行ファイル (java.exe)|java.exe|すべてのファイル (*.*)|*.*"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _javaPathBox.Text = dialog.FileName;
            }
        }

        private void BrowseBrowser()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "ブラウザの実行ファイルを選択してください（空欄ならFirefox ESRを自動検出）",
                Filter = "ブラウザ実行ファイル (firefox.exe)|firefox.exe|実行ファイル (*.exe)|*.exe|すべてのファイル (*.*)|*.*"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _browserPathBox.Text = dialog.FileName;
            }
        }

        private void BrowseFolder(TextBox target)
        {
            using var dialog = new FolderBrowserDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                target.Text = dialog.SelectedPath;
            }
        }

        private void SaveButton_Click(object? sender, EventArgs e)
        {
            string jarPath = _jarPathBox.Text.Trim();
            if (jarPath.Length > 0 && !File.Exists(jarPath))
            {
                MessageBox.Show(this,
                    "指定されたサーバーjarが見つかりません。パスを確認してください。",
                    "サーバー設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string browserPath = _browserPathBox.Text.Trim();
            if (browserPath.Length > 0 && !File.Exists(browserPath))
            {
                MessageBox.Show(this,
                    "指定されたブラウザが見つかりません。パスを確認するか、空欄にしてFirefox ESRの自動検出にしてください。",
                    "サーバー設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_maxMemoryBox.Value < _minMemoryBox.Value)
            {
                MessageBox.Show(this,
                    "最大メモリは最小メモリ以上にしてください。",
                    "サーバー設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Settings.JarPath = jarPath;
            Settings.JavaPath = string.IsNullOrWhiteSpace(_javaPathBox.Text) ? "java" : _javaPathBox.Text.Trim();
            Settings.WorkingDirectory = _workingDirectoryBox.Text.Trim();
            Settings.BackupDirectory = _backupDirectoryBox.Text.Trim();
            Settings.BrowserPath = browserPath;
            Settings.ExtraArguments = _extraArgumentsBox.Text.Trim();
            Settings.MinMemoryMb = (int)_minMemoryBox.Value;
            Settings.MaxMemoryMb = (int)_maxMemoryBox.Value;
            Settings.AutoRestart = _autoRestartBox.Checked;

            try
            {
                Settings.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "設定の保存に失敗しました: " + ex.Message,
                    "サーバー設定", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
