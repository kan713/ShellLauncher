using System.Diagnostics;

namespace WinFormsApp1
{
    /// <summary>
    /// システム全体のプロセス一覧を表示する内蔵タスクマネージャー。
    /// 名前・PID・CPU使用率・メモリを2秒ごとに更新し、選択プロセスを終了できる。
    /// CPU使用率は累計CPU時間の差分から求める。取得コストの高い情報
    /// （実行ファイルパス・スレッド・起動時刻など）は読みに行かない。
    /// </summary>
    public class SystemTaskManagerForm : Form
    {
        /// <summary>終了するとOSが不安定・再起動するおそれのある重要プロセス。</summary>
        private static readonly HashSet<string> CriticalProcessNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "System", "Idle", "Registry", "Secure System", "Memory Compression",
                "smss", "csrss", "wininit", "winlogon", "services", "lsass",
                "svchost", "dwm", "explorer", "fontdrvhost"
            };

        private readonly ListView _listView = new ListView();
        private readonly Label _summaryLabel = new Label();
        private readonly Button _killButton = new Button();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();

        // CPU使用率の差分計算用（前回サンプル）。終了したPIDは毎回作り直して落とす。
        private Dictionary<int, TimeSpan> _lastCpuTimes = new Dictionary<int, TimeSpan>();
        private DateTime _lastSampleAt = DateTime.MinValue;

        // 並び替え（既定はメモリ降順）。列: 0=名前 1=PID 2=CPU 3=メモリ
        private int _sortColumn = 3;
        private bool _sortAscending;
        private List<ProcessRow> _lastRows = new List<ProcessRow>();

        private sealed class ProcessRow
        {
            public required string Name { get; init; }
            public required int Id { get; init; }
            public double? CpuPercent { get; init; }
            public long WorkingSetBytes { get; init; }
        }

        public SystemTaskManagerForm()
        {
            Text = "タスクマネージャー（内蔵）";
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(640, 420);
            StartPosition = FormStartPosition.CenterParent;

            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                Padding = new Padding(12, 8, 12, 4)
            };
            _summaryLabel.Dock = DockStyle.Fill;
            _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            _summaryLabel.Font = new Font(Font, FontStyle.Bold);
            topPanel.Controls.Add(_summaryLabel);

            _listView.Dock = DockStyle.Fill;
            _listView.View = View.Details;
            _listView.FullRowSelect = true;
            _listView.MultiSelect = false;
            _listView.GridLines = true;
            _listView.HideSelection = false;
            _listView.Columns.Add("名前", 300);
            _listView.Columns.Add("PID", 90, HorizontalAlignment.Right);
            _listView.Columns.Add("CPU使用率", 110, HorizontalAlignment.Right);
            _listView.Columns.Add("メモリ", 140, HorizontalAlignment.Right);
            EnableDoubleBuffering(_listView);
            _listView.ColumnClick += OnColumnClick;
            _listView.SelectedIndexChanged += (_, _) => UpdateKillButton();
            _listView.DoubleClick += (_, _) => KillSelectedProcess();
            _listView.Resize += (_, _) => AdjustNameColumnWidth();

            var bottomPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                Padding = new Padding(12, 8, 12, 12),
                WrapContents = false
            };
            _killButton.Text = "選択プロセスを終了";
            _killButton.Width = 190;
            _killButton.Height = 36;
            _killButton.Margin = new Padding(0, 0, 8, 0);
            _killButton.Enabled = false;
            var closeButton = new Button
            {
                Text = "閉じる",
                Width = 110,
                Height = 36,
                Margin = new Padding(0, 0, 8, 0)
            };
            var noteLabel = new Label
            {
                Text = "2秒ごとに更新 / 列見出しクリックで並び替え",
                AutoSize = true,
                Margin = new Padding(8, 10, 0, 0)
            };
            bottomPanel.Controls.Add(_killButton);
            bottomPanel.Controls.Add(closeButton);
            bottomPanel.Controls.Add(noteLabel);

            Controls.Add(_listView);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            _killButton.Click += (_, _) => KillSelectedProcess();
            closeButton.Click += (_, _) => Close();

            FormClosed += (_, _) =>
            {
                _timer.Stop();
                _timer.Dispose();
            };

            _timer.Interval = 2000;
            _timer.Tick += (_, _) => RefreshProcesses();
            _timer.Start();
            RefreshProcesses();
            AdjustNameColumnWidth();
        }

        private static void EnableDoubleBuffering(ListView listView)
        {
            // 2秒ごとの全行差し替えでちらつかないよう、保護プロパティを有効化する
            typeof(ListView)
                .GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(listView, true);
        }

        private void AdjustNameColumnWidth()
        {
            if (_listView.Columns.Count < 4)
            {
                return;
            }

            int others = _listView.Columns[1].Width
                + _listView.Columns[2].Width
                + _listView.Columns[3].Width;
            int width = _listView.ClientSize.Width - others - 4;
            if (width > 120)
            {
                _listView.Columns[0].Width = width;
            }
        }

        private void RefreshProcesses()
        {
            DateTime now = DateTime.Now;
            double elapsedSeconds = (now - _lastSampleAt).TotalSeconds;
            var rows = new List<ProcessRow>();
            var cpuTimes = new Dictionary<int, TimeSpan>();
            // 間隔が短く差分を取れないときは前回のCPU使用率を表示し続ける
            var previousCpuPercents = _lastRows
                .Where(row => row.CpuPercent.HasValue)
                .ToDictionary(row => row.Id, row => row.CpuPercent);
            long totalWorkingSet = 0;

            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    int id;
                    string name;
                    long workingSet = 0;
                    TimeSpan cpuTime = TimeSpan.Zero;
                    bool hasCpuTime = false;
                    try
                    {
                        id = process.Id;
                        name = process.ProcessName;
                    }
                    catch
                    {
                        // 列挙直後に終了したプロセスは飛ばす
                        continue;
                    }

                    try
                    {
                        workingSet = process.WorkingSet64;
                    }
                    catch
                    {
                        // 権限等で読めない場合は0として表示する
                    }

                    try
                    {
                        cpuTime = process.TotalProcessorTime;
                        hasCpuTime = true;
                    }
                    catch
                    {
                        // システムプロセス等は読めないことがある
                    }

                    double? cpuPercent = null;
                    if (hasCpuTime)
                    {
                        cpuTimes[id] = cpuTime;
                        if (elapsedSeconds > 0.5
                            && _lastCpuTimes.TryGetValue(id, out TimeSpan lastCpuTime)
                            && cpuTime >= lastCpuTime)
                        {
                            double percent = (cpuTime - lastCpuTime).TotalSeconds
                                / elapsedSeconds
                                / Math.Max(1, Environment.ProcessorCount)
                                * 100.0;
                            cpuPercent = Math.Clamp(percent, 0, 100);
                        }
                    }

                    if (cpuPercent == null && elapsedSeconds <= 0.5
                        && previousCpuPercents.TryGetValue(id, out double? previousPercent))
                    {
                        cpuPercent = previousPercent;
                    }

                    totalWorkingSet += workingSet;
                    rows.Add(new ProcessRow
                    {
                        Name = name,
                        Id = id,
                        CpuPercent = cpuPercent,
                        WorkingSetBytes = workingSet
                    });
                }
            }

            // 終了直後の再取得など間隔が短いときは基準を更新せず、
            // 次回サンプルで長めの区間の平均としてCPU使用率を求める
            if (elapsedSeconds > 0.5)
            {
                _lastCpuTimes = cpuTimes;
                _lastSampleAt = now;
            }

            _lastRows = rows;
            SortRows(rows);
            RebuildList(rows);

            _summaryLabel.Text =
                $"{rows.Count} プロセス / メモリ（ワーキングセット）合計 " +
                $"{totalWorkingSet / 1024.0 / 1024.0 / 1024.0:F2} GB";
            UpdateKillButton();
        }

        private void SortRows(List<ProcessRow> rows)
        {
            Comparison<ProcessRow> comparison = _sortColumn switch
            {
                0 => (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase),
                1 => (a, b) => a.Id.CompareTo(b.Id),
                2 => (a, b) => (a.CpuPercent ?? -1).CompareTo(b.CpuPercent ?? -1),
                _ => (a, b) => a.WorkingSetBytes.CompareTo(b.WorkingSetBytes)
            };
            rows.Sort((a, b) =>
            {
                int result = comparison(a, b);
                if (result == 0)
                {
                    result = a.Id.CompareTo(b.Id);
                }

                return _sortAscending ? result : -result;
            });
        }

        private void RebuildList(List<ProcessRow> rows)
        {
            int? selectedId = GetSelectedProcessId();
            int topIndex = _listView.TopItem?.Index ?? 0;

            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                foreach (ProcessRow row in rows)
                {
                    var item = new ListViewItem(row.Name)
                    {
                        Tag = row.Id
                    };
                    item.SubItems.Add(row.Id.ToString());
                    item.SubItems.Add(row.CpuPercent.HasValue
                        ? $"{row.CpuPercent.Value:F1} %"
                        : "-");
                    item.SubItems.Add(FormatMemory(row.WorkingSetBytes));
                    if (row.Id == selectedId)
                    {
                        item.Selected = true;
                        item.Focused = true;
                    }

                    _listView.Items.Add(item);
                }

                if (_listView.Items.Count > 0 && topIndex > 0)
                {
                    _listView.TopItem = _listView.Items[
                        Math.Min(topIndex, _listView.Items.Count - 1)];
                }
            }
            finally
            {
                _listView.EndUpdate();
            }
        }

        private static string FormatMemory(long bytes)
        {
            double mb = bytes / 1024.0 / 1024.0;
            return mb >= 1024 ? $"{mb / 1024.0:F2} GB" : $"{mb:F0} MB";
        }

        private int? GetSelectedProcessId()
        {
            return _listView.SelectedItems.Count > 0
                ? _listView.SelectedItems[0].Tag as int?
                : null;
        }

        private void UpdateKillButton()
        {
            _killButton.Enabled = GetSelectedProcessId() != null;
        }

        private void OnColumnClick(object? sender, ColumnClickEventArgs e)
        {
            if (_sortColumn == e.Column)
            {
                _sortAscending = !_sortAscending;
            }
            else
            {
                _sortColumn = e.Column;
                // 名前・PIDは昇順、CPU・メモリは降順を既定にする
                _sortAscending = e.Column <= 1;
            }

            // 再取得せず、直近サンプルの並び替えだけで済ませる
            SortRows(_lastRows);
            RebuildList(_lastRows);
            UpdateKillButton();
        }

        private void KillSelectedProcess()
        {
            if (_listView.SelectedItems.Count == 0)
            {
                return;
            }

            ListViewItem item = _listView.SelectedItems[0];
            if (item.Tag is not int pid)
            {
                return;
            }

            string name = item.Text;
            bool isSelf = pid == Environment.ProcessId;
            bool isCritical = isSelf
                || pid <= 4
                || CriticalProcessNames.Contains(name);

            if (isCritical)
            {
                string reason = isSelf
                    ? "これはShellLauncher自身です。終了するとランチャーが閉じ、" +
                      "シェルとして動作している場合は操作できなくなるおそれがあります。"
                    : "これはWindowsの動作に必要な重要プロセスです。" +
                      "終了するとシステムが不安定になったり、強制的に再起動したりするおそれがあります。";
                var first = MessageBox.Show(this,
                    $"「{name}」(PID {pid}) を終了しようとしています。\n\n{reason}\n\n本当に終了しますか？",
                    "タスクマネージャー（内蔵）",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (first != DialogResult.Yes)
                {
                    return;
                }

                var second = MessageBox.Show(this,
                    $"最終確認です。「{name}」(PID {pid}) を本当に終了しますか？",
                    "タスクマネージャー（内蔵）",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (second != DialogResult.Yes)
                {
                    return;
                }
            }
            else
            {
                var result = MessageBox.Show(this,
                    $"「{name}」(PID {pid}) を終了しますか？\n保存されていないデータは失われます。",
                    "タスクマネージャー（内蔵）",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                if (result != DialogResult.Yes)
                {
                    return;
                }
            }

            try
            {
                using Process process = Process.GetProcessById(pid);
                // 子プロセスまでは巻き込まず、選択したプロセスだけを終了する
                process.Kill();
            }
            catch (ArgumentException)
            {
                MessageBox.Show(this,
                    $"「{name}」(PID {pid}) は既に終了しています。",
                    "タスクマネージャー（内蔵）",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    $"「{name}」(PID {pid}) の終了に失敗しました。\n" +
                    "権限が不足している可能性があります。\n" + ex.Message,
                    "タスクマネージャー（内蔵）",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            RefreshProcesses();
        }
    }
}
