using System.IO;

namespace WinFormsApp1
{
    /// <summary>
    /// デジタルサイネージ用全画面表示。
    /// コンテンツフォルダの画像をスライドショー表示し、時計とテロップを重ねる。
    /// 管理画面へ戻るには右下ボタン（またはEsc）からPIN入力が必要。
    /// フォルダの中身は定期的に再読込するので、画像を差し替えるだけで更新できる。
    /// </summary>
    public class SignageForm : Form
    {
        private readonly ServerSettings _settings;
        private readonly PictureBox _picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        private readonly Label _clock = new()
        {
            AutoSize = true, ForeColor = Color.White, BackColor = Color.FromArgb(120, 0, 0, 0),
            Font = new Font("Yu Gothic UI", 28, FontStyle.Bold), Padding = new Padding(12, 6, 12, 6)
        };
        private readonly Label _ticker = new()
        {
            Dock = DockStyle.Bottom, Height = 48, ForeColor = Color.White,
            BackColor = Color.FromArgb(180, 0, 0, 0),
            Font = new Font("Yu Gothic UI", 20), TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };
        private readonly Button _admin = new()
        {
            Text = "管理", Width = 72, Height = 40,
            ForeColor = Color.White, BackColor = Color.FromArgb(90, 0, 0, 0),
            FlatStyle = FlatStyle.Flat
        };
        private readonly System.Windows.Forms.Timer _slideTimer = new();
        private readonly System.Windows.Forms.Timer _clockTimer = new() { Interval = 1000 };
        private List<string> _images = new();
        private int _index;

        public SignageForm(ServerSettings settings)
        {
            _settings = settings;
            Text = "Digital Signage";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            BackColor = Color.Black;
            KeyPreview = true;

            Controls.Add(_picture);
            Controls.Add(_ticker);
            Controls.Add(_clock);
            Controls.Add(_admin);
            _clock.BringToFront();
            _admin.BringToFront();
            _ticker.Visible = !string.IsNullOrWhiteSpace(_settings.SignageTickerText);
            _ticker.Text = _settings.SignageTickerText;

            _admin.Click += (_, _) => RequestAdmin();
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) RequestAdmin(); };
            Resize += (_, _) => LayoutOverlay();

            _slideTimer.Interval = Math.Max(3, _settings.SignageSlideSeconds) * 1000;
            _slideTimer.Tick += (_, _) => NextSlide();
            _clockTimer.Tick += (_, _) =>
            {
                _clock.Text = DateTime.Now.ToString("M月d日(ddd) HH:mm");
                LayoutOverlay();
            };

            LoadImages();
            ShowCurrent();
            _slideTimer.Start();
            _clockTimer.Start();
            LayoutOverlay();
        }

        private string ContentDirectory =>
            string.IsNullOrWhiteSpace(_settings.SignageContentDirectory)
                ? Path.Combine(AppContext.BaseDirectory, "signage")
                : _settings.SignageContentDirectory;

        private void LoadImages()
        {
            try
            {
                Directory.CreateDirectory(ContentDirectory);
                _images = Directory.GetFiles(ContentDirectory)
                    .Where(f => new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" }
                        .Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .OrderBy(f => f)
                    .ToList();
            }
            catch
            {
                _images = new List<string>();
            }
        }

        private void ShowCurrent()
        {
            if (_images.Count == 0)
            {
                _picture.Image = null;
                _ticker.Visible = true;
                _ticker.Text = $"コンテンツフォルダに画像を入れてください: {ContentDirectory}";
                return;
            }
            try
            {
                // ファイルをロックしないようコピーして読む（差し替え更新のため）
                using var fs = new FileStream(_images[_index % _images.Count], FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var image = Image.FromStream(fs);
                var old = _picture.Image;
                _picture.Image = new Bitmap(image);
                old?.Dispose();
            }
            catch
            {
                // 読めない画像は飛ばす
            }
        }

        private void NextSlide()
        {
            LoadImages(); // 差し替え・追加を拾う
            if (_images.Count > 0) _index = (_index + 1) % _images.Count;
            ShowCurrent();
        }

        private void LayoutOverlay()
        {
            _clock.Left = Math.Max(0, ClientSize.Width - _clock.Width - 16);
            _clock.Top = 16;
            _admin.Left = Math.Max(0, ClientSize.Width - _admin.Width - 12);
            _admin.Top = Math.Max(0, ClientSize.Height - _admin.Height - (_ticker.Visible ? _ticker.Height : 0) - 12);
        }

        private void RequestAdmin()
        {
            using var dialog = new Form
            {
                Text = "管理ロック", Width = 320, Height = 170,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false, MinimizeBox = false
            };
            var label = new Label { Text = "PINを入力してください", Left = 16, Top = 16, AutoSize = true };
            var input = new TextBox { Left = 16, Top = 48, Width = 270, UseSystemPasswordChar = true };
            var ok = new Button { Text = "解除", Left = 110, Top = 88, Width = 90, DialogResult = DialogResult.OK };
            dialog.Controls.AddRange(new Control[] { label, input, ok });
            dialog.AcceptButton = ok;
            if (dialog.ShowDialog(this) == DialogResult.OK && input.Text == _settings.AdminPin)
            {
                Close();
            }
        }
    }
}
