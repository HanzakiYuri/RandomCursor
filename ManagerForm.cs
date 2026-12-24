using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace RandomCursor
{
    internal sealed class ManagerForm : Form
    {
        private static readonly string[] RoleDescriptions = new[]
        {
            "Mũi tên chính (Arrow)",
            "Trợ giúp (Help)",
            "Đang chạy nền (AppStarting)",
            "Đang bận (Wait)",
            "Chính xác (Crosshair)",
            "Chọn văn bản (IBeam)",
            "Viết tay (NWPen)",
            "Không khả dụng (No)",
            "Kéo dọc (SizeNS)",
            "Kéo ngang (SizeWE)",
            "Kéo chéo 1 (SizeNWSE)",
            "Kéo chéo 2 (SizeNESW)",
            "Di chuyển (SizeAll)",
            "Chọn thay thế (UpArrow)",
            "Bàn tay / Link (Hand)",
            "Ghim vị trí (Pin)",
            "Người (Person)"
        };

        private readonly SchemeEntry _scheme;
        private readonly AppConfig _cfg;
        private readonly List<SchemeEntry> _allSchemes;
        private readonly CursorHandleCache _previewCache;

        private Font _fontTitle;
        private Font _fontSubBold;
        private Font _fontSmall;
        private Label _lblName;
        private Label _lblSource;
        private Label _lblFolder;
        private Label _lblHealth;
        private ListView _lvRoles;
        private CursorPreviewBox _previewBox;
        private Label _lblPreviewRole;
        private HandButton _btnReplace;
        private HandButton _btnClearRole;
        private Timer _animTimer;

        public bool Changed { get; private set; }
        public bool Deleted { get; private set; }
        public string StatusMessage { get; private set; }

        public ManagerForm(SchemeEntry scheme, AppConfig cfg, List<SchemeEntry> allSchemes, CursorHandleCache previewCache)
        {
            _scheme = scheme;
            _cfg = cfg;
            _allSchemes = allSchemes;
            _previewCache = previewCache;

            _fontTitle = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold);
            _fontSubBold = new Font("Segoe UI Semibold", 9.25f, FontStyle.Bold);
            _fontSmall = new Font("Segoe UI", 8.5f);

            Text = "Quản lý & Kiểm tra bộ con trỏ";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            ClientSize = new Size(724, 536);
            BackColor = UiTheme.BgForm;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Segoe UI", 9.25f);

            BuildLayout();

            _animTimer = new Timer { Interval = 150 };
            _animTimer.Tick += delegate
            {
                if (Visible) _previewBox.StepAnimation();
            };

            RefreshDetails();
        }

        private void BuildLayout()
        {
            SuspendLayout();

            // Header rounded card
            var pnlHeader = new RoundedPanel
            {
                Location = new Point(18, 14),
                Size = new Size(688, 92),
                CornerRadius = 14,
                CardBackColor = UiTheme.BgCard,
                BorderColor = UiTheme.BorderCard
            };
            pnlHeader.SuspendLayout();
            Controls.Add(pnlHeader);

            var pnlDot = new RoundedPanel
            {
                Location = new Point(14, 15),
                Size = new Size(7, 22),
                CornerRadius = 3,
                CardBackColor = UiTheme.PrimaryPink,
                BorderColor = UiTheme.PrimaryPinkBorder
            };
            pnlHeader.Controls.Add(pnlDot);

            _lblName = new Label
            {
                Font = _fontTitle,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                Location = new Point(28, 11),
                Size = new Size(416, 28),
                AutoEllipsis = true
            };
            pnlHeader.Controls.Add(_lblName);

            var btnRename = new HandButton
            {
                Text = "Đổi tên",
                Location = new Point(454, 11),
                Size = new Size(92, 30)
            };
            UiTheme.StyleSoftPinkButton(btnRename, 10, UiTheme.BgCard);
            btnRename.Click += OnRenameClick;
            pnlHeader.Controls.Add(btnRename);

            var btnOpenDir = new HandButton
            {
                Text = "Mở thư mục",
                Location = new Point(554, 11),
                Size = new Size(120, 30)
            };
            UiTheme.StyleSecondaryButton(btnOpenDir, 10, UiTheme.BgCard);
            btnOpenDir.Click += OnOpenFolderClick;
            pnlHeader.Controls.Add(btnOpenDir);

            _lblSource = new Label
            {
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgCard,
                Location = new Point(16, 46),
                Size = new Size(420, 18),
                Font = _fontSmall
            };
            pnlHeader.Controls.Add(_lblSource);

            _lblHealth = new Label
            {
                ForeColor = UiTheme.SuccessText,
                BackColor = UiTheme.BgCard,
                Location = new Point(440, 46),
                Size = new Size(234, 18),
                Font = _fontSubBold,
                TextAlign = ContentAlignment.MiddleRight
            };
            pnlHeader.Controls.Add(_lblHealth);

            _lblFolder = new Label
            {
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(16, 66),
                Size = new Size(658, 18),
                Font = _fontSmall,
                AutoEllipsis = true
            };
            pnlHeader.Controls.Add(_lblFolder);
            pnlHeader.ResumeLayout(false);

            // Left rounded card containing ListView
            var pnlList = new RoundedPanel
            {
                Location = new Point(18, 116),
                Size = new Size(508, 352),
                CornerRadius = 14,
                CardBackColor = UiTheme.BgCard,
                BorderColor = UiTheme.BorderCard
            };
            pnlList.SuspendLayout();
            Controls.Add(pnlList);

            _lvRoles = new ListView
            {
                Location = new Point(8, 8),
                Size = new Size(492, 336),
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false,
                BackColor = UiTheme.BgCard,
                ForeColor = UiTheme.TextPrimary,
                BorderStyle = BorderStyle.None
            };
            _lvRoles.Columns.Add("Vị trí", 170);
            _lvRoles.Columns.Add("Tên file", 160);
            _lvRoles.Columns.Add("Dung lượng", 76, HorizontalAlignment.Right);
            _lvRoles.Columns.Add("Trạng thái", 78);
            _lvRoles.SelectedIndexChanged += OnRoleSelected;
            _lvRoles.DoubleClick += OnReplaceRoleClick;
            pnlList.Controls.Add(_lvRoles);
            pnlList.ResumeLayout(false);

            // Right rounded card for preview and role actions
            var pnlRight = new RoundedPanel
            {
                Location = new Point(536, 116),
                Size = new Size(170, 352),
                CornerRadius = 14,
                CardBackColor = UiTheme.BgCard,
                BorderColor = UiTheme.BorderCard
            };
            pnlRight.SuspendLayout();
            Controls.Add(pnlRight);

            pnlRight.Controls.Add(new Label
            {
                Text = "Xem trước vị trí",
                Font = _fontSubBold,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                Location = new Point(10, 12),
                Size = new Size(150, 20),
                TextAlign = ContentAlignment.MiddleCenter
            });

            _previewBox = new CursorPreviewBox
            {
                Location = new Point(37, 38),
                Size = new Size(96, 96),
                CornerRadius = 14,
                OuterBackColor = UiTheme.BgCard
            };
            pnlRight.Controls.Add(_previewBox);

            _lblPreviewRole = new Label
            {
                Text = "—",
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgCard,
                Location = new Point(10, 140),
                Size = new Size(150, 36),
                Font = _fontSmall,
                TextAlign = ContentAlignment.TopCenter
            };
            pnlRight.Controls.Add(_lblPreviewRole);

            _btnReplace = new HandButton
            {
                Text = "Thay thế file...",
                Font = _fontSubBold,
                Location = new Point(14, 184),
                Size = new Size(142, 34),
                Enabled = false
            };
            UiTheme.StylePrimaryButton(_btnReplace, 12, UiTheme.BgCard);
            _btnReplace.Click += OnReplaceRoleClick;
            pnlRight.Controls.Add(_btnReplace);

            _btnClearRole = new HandButton
            {
                Text = "Bỏ vị trí này",
                Location = new Point(14, 226),
                Size = new Size(142, 32),
                Enabled = false
            };
            UiTheme.StyleSecondaryButton(_btnClearRole, 10, UiTheme.BgCard);
            _btnClearRole.Click += OnClearRoleClick;
            pnlRight.Controls.Add(_btnClearRole);

            var btnApply = new HandButton
            {
                Text = "Áp dụng bộ này",
                Location = new Point(14, 266),
                Size = new Size(142, 32)
            };
            UiTheme.StyleSoftPinkButton(btnApply, 10, UiTheme.BgCard);
            btnApply.Click += OnApplyClick;
            pnlRight.Controls.Add(btnApply);

            var btnExport = new HandButton
            {
                Text = "Xuất ra .zip",
                Location = new Point(14, 306),
                Size = new Size(142, 32)
            };
            UiTheme.StyleSecondaryButton(btnExport, 10, UiTheme.BgCard);
            btnExport.Click += OnExportClick;
            pnlRight.Controls.Add(btnExport);

            pnlRight.ResumeLayout(false);

            // Bottom buttons
            var btnDelete = new HandButton
            {
                Text = "Xóa bộ con trỏ khỏi máy",
                Location = new Point(18, 482),
                Size = new Size(206, 36)
            };
            UiTheme.StyleDangerButton(btnDelete, 12, UiTheme.BgForm);
            btnDelete.Click += OnDeleteClick;
            Controls.Add(btnDelete);

            var btnClose = new HandButton
            {
                Text = "Đóng",
                Location = new Point(602, 482),
                Size = new Size(104, 36)
            };
            UiTheme.StyleSecondaryButton(btnClose, 12, UiTheme.BgForm);
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            ResumeLayout(false);
        }

        private void RefreshDetails()
        {
            _lblName.Text = _scheme.Name;
            _lblSource.Text = _scheme.IsCustomPack
                ? "Nguồn: Thư mục con trỏ do bạn chọn"
                : "Nguồn: Windows Registry (HKCU\\Control Panel\\Cursors\\Schemes)";

            string folder = CursorService.GetSchemeFolder(_scheme);
            long totalBytes = 0;
            int validCount = 0;
            int missingCount = 0;

            _lvRoles.BeginUpdate();
            _lvRoles.Items.Clear();

            var countedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < CursorService.SchemeRoles.Length; i++)
            {
                string p = (_scheme.Paths != null && i < _scheme.Paths.Length) ? _scheme.Paths[i] : "";
                string fileName = "—";
                string sizeText = "—";
                string statusText = "Trống";
                Color rowColor = UiTheme.TextSecondary;

                if (!string.IsNullOrEmpty(p))
                {
                    fileName = Path.GetFileName(p);
                    if (File.Exists(p))
                    {
                        var fi = new FileInfo(p);
                        if (countedFiles.Add(p)) totalBytes += fi.Length;
                        sizeText = FormatSize(fi.Length);
                        statusText = "Hợp lệ";
                        rowColor = UiTheme.SuccessText;
                        validCount++;
                    }
                    else
                    {
                        statusText = "Thiếu file";
                        rowColor = UiTheme.ErrorText;
                        missingCount++;
                    }
                }

                var item = new ListViewItem(RoleDescriptions[i]);
                item.SubItems.Add(fileName);
                item.SubItems.Add(sizeText);
                item.SubItems.Add(statusText);
                item.ForeColor = rowColor;
                item.Tag = i;
                _lvRoles.Items.Add(item);
            }

            _lvRoles.EndUpdate();

            _lblFolder.Text = "Thư mục: " + (folder ?? "(Không xác định)") + "  |  Tổng dung lượng: " + FormatSize(totalBytes);
            _lblHealth.Text = missingCount > 0
                ? string.Format("Hợp lệ: {0}/17  (Thiếu {1})", validCount, missingCount)
                : string.Format("Đủ {0}/17 con trỏ", validCount);
            _lblHealth.ForeColor = missingCount > 0 ? UiTheme.WarnText : UiTheme.SuccessText;

            if (_lvRoles.Items.Count > 0)
            {
                _lvRoles.Items[0].Selected = true;
            }
        }

        private void OnRoleSelected(object sender, EventArgs e)
        {
            if (_lvRoles.SelectedItems.Count == 0)
            {
                _btnReplace.Enabled = false;
                _btnClearRole.Enabled = false;
                _previewBox.SetCursorHandle(IntPtr.Zero, false);
                _animTimer.Stop();
                _lblPreviewRole.Text = "—";
                return;
            }

            int idx = (int)_lvRoles.SelectedItems[0].Tag;
            _btnReplace.Enabled = true;
            string p = (_scheme.Paths != null && idx < _scheme.Paths.Length) ? _scheme.Paths[idx] : "";
            _btnClearRole.Enabled = !string.IsNullOrEmpty(p);
            _lblPreviewRole.Text = CursorService.SchemeRoles[idx] + "\n" + (string.IsNullOrEmpty(p) ? "(Mặc định)" : Path.GetFileName(p));

            if (!string.IsNullOrEmpty(p) && File.Exists(p))
            {
                IntPtr h = _previewCache.GetOrLoad(p);
                bool ani = p.EndsWith(".ani", StringComparison.OrdinalIgnoreCase);
                _previewBox.SetCursorHandle(h, ani);
                if (ani && !_animTimer.Enabled) _animTimer.Start();
                else if (!ani && _animTimer.Enabled) _animTimer.Stop();
            }
            else
            {
                _previewBox.SetCursorHandle(IntPtr.Zero, false);
                if (_animTimer.Enabled) _animTimer.Stop();
            }
        }

        private void OnRenameClick(object sender, EventArgs e)
        {
            using (var dlg = new PromptInputDialog("Đổi tên bộ con trỏ", "Nhập tên mới:", _scheme.Name))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    CursorService.RenameScheme(_scheme, dlg.InputText, _cfg);
                    Changed = true;
                    StatusMessage = "Đã đổi tên thành: " + _scheme.Name;
                    RefreshDetails();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Lỗi đổi tên", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            string folder = CursorService.GetSchemeFolder(_scheme);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                Process.Start("explorer.exe", folder);
            }
            else
            {
                MessageBox.Show(this, "Không tìm thấy thư mục chứa file của bộ con trỏ này.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnReplaceRoleClick(object sender, EventArgs e)
        {
            if (_lvRoles.SelectedItems.Count == 0) return;
            int idx = (int)_lvRoles.SelectedItems[0].Tag;

            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Chọn file con trỏ thay thế cho " + CursorService.SchemeRoles[idx];
                ofd.Filter = "Cursor Files (*.ani;*.cur)|*.ani;*.cur|Tất cả file (*.*)|*.*";
                string dir = CursorService.GetSchemeFolder(_scheme);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) ofd.InitialDirectory = dir;
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    CursorService.ReplaceRoleCursor(_scheme, idx, ofd.FileName);
                    Changed = true;
                    StatusMessage = "Đã cập nhật vị trí " + CursorService.SchemeRoles[idx] + " cho '" + _scheme.Name + "'.";
                    RefreshDetails();
                    if (idx < _lvRoles.Items.Count) _lvRoles.Items[idx].Selected = true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Lỗi thay thế con trỏ", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnClearRoleClick(object sender, EventArgs e)
        {
            if (_lvRoles.SelectedItems.Count == 0) return;
            int idx = (int)_lvRoles.SelectedItems[0].Tag;
            try
            {
                CursorService.ReplaceRoleCursor(_scheme, idx, "");
                Changed = true;
                StatusMessage = "Đã bỏ vị trí " + CursorService.SchemeRoles[idx] + " khỏi '" + _scheme.Name + "'.";
                RefreshDetails();
                if (idx < _lvRoles.Items.Count) _lvRoles.Items[idx].Selected = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnApplyClick(object sender, EventArgs e)
        {
            try
            {
                CursorService.ApplyScheme(_scheme, null);
                Changed = true;
                StatusMessage = "Đã áp dụng bộ: " + _scheme.Name;
                MessageBox.Show(this, "Đã áp dụng bộ con trỏ '" + _scheme.Name + "'.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnExportClick(object sender, EventArgs e)
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "Xuất bộ con trỏ ra file .zip";
                sfd.Filter = "ZIP Archive (*.zip)|*.zip";
                sfd.FileName = CursorService.SanitizeFolderName(_scheme.Name) + ".zip";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    CursorService.ExportSchemeToZip(_scheme, sfd.FileName);
                    StatusMessage = "Đã xuất ra: " + Path.GetFileName(sfd.FileName);
                    MessageBox.Show(this, "Đã xuất thành công ra:\n" + sfd.FileName, "Xuất .zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Lỗi xuất .zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnDeleteClick(object sender, EventArgs e)
        {
            using (var dlg = new ConfirmDeleteDialog(_scheme, _cfg))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    CursorService.DeleteSchemeFromMachine(_scheme, dlg.DeleteFiles, _cfg, _allSchemes);
                    Changed = true;
                    Deleted = true;
                    StatusMessage = "Đã xóa bộ con trỏ: " + _scheme.Name;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Lỗi khi xóa", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.00") + " MB";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null)
                {
                    _animTimer.Stop();
                    _animTimer.Dispose();
                }
                if (_fontTitle != null) _fontTitle.Dispose();
                if (_fontSubBold != null) _fontSubBold.Dispose();
                if (_fontSmall != null) _fontSmall.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class PromptInputDialog : Form
    {
        private readonly TextBox _txt;
        private readonly Font _fontBold;
        public string InputText { get { return _txt.Text.Trim(); } }

        public PromptInputDialog(string title, string prompt, string initialValue)
        {
            _fontBold = new Font("Segoe UI Semibold", 9.25f, FontStyle.Bold);

            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            ClientSize = new Size(380, 148);
            BackColor = UiTheme.BgForm;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Segoe UI", 9.25f);

            Controls.Add(new Label
            {
                Text = prompt,
                Location = new Point(18, 16),
                AutoSize = true,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgForm,
                Font = _fontBold
            });

            var pnlInput = new RoundedPanel
            {
                Location = new Point(18, 42),
                Size = new Size(344, 34),
                CornerRadius = 10,
                CardBackColor = UiTheme.BgCard,
                BorderColor = UiTheme.PrimaryPinkBorder
            };
            Controls.Add(pnlInput);

            _txt = new TextBox
            {
                Text = initialValue ?? "",
                Location = new Point(10, 7),
                Size = new Size(324, 22),
                BackColor = UiTheme.BgCard,
                ForeColor = UiTheme.TextPrimary,
                BorderStyle = BorderStyle.None
            };
            pnlInput.Controls.Add(_txt);

            var btnOk = new HandButton
            {
                Text = "Lưu",
                DialogResult = DialogResult.OK,
                Font = _fontBold,
                Location = new Point(190, 96),
                Size = new Size(82, 34)
            };
            UiTheme.StylePrimaryButton(btnOk, 11, UiTheme.BgForm);
            Controls.Add(btnOk);

            var btnCancel = new HandButton
            {
                Text = "Hủy",
                DialogResult = DialogResult.Cancel,
                Location = new Point(280, 96),
                Size = new Size(82, 34)
            };
            UiTheme.StyleSecondaryButton(btnCancel, 11, UiTheme.BgForm);
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _fontBold != null) _fontBold.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ConfirmDeleteDialog : Form
    {
        private readonly CheckBox _chkDeleteFiles;
        private readonly Font _fontBold;
        public bool DeleteFiles { get { return _chkDeleteFiles != null && _chkDeleteFiles.Checked; } }

        public ConfirmDeleteDialog(SchemeEntry scheme, AppConfig cfg)
        {
            _fontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            Text = "Xóa bộ con trỏ khỏi máy";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            ClientSize = new Size(460, 228);
            BackColor = UiTheme.BgForm;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Segoe UI", 9.25f);

            string folder = CursorService.GetSchemeFolder(scheme);
            bool safeToDelete = CursorService.IsSafeToDeleteFolder(folder, cfg);

            var pnlInfo = new RoundedPanel
            {
                Location = new Point(18, 16),
                Size = new Size(424, 146),
                CornerRadius = 14,
                CardBackColor = UiTheme.BgCard,
                BorderColor = UiTheme.BorderCard
            };
            pnlInfo.SuspendLayout();
            Controls.Add(pnlInfo);

            pnlInfo.Controls.Add(new Label
            {
                Text = "Bạn chắc chắn muốn xóa bộ con trỏ '" + scheme.Name + "'?",
                Font = _fontBold,
                Location = new Point(16, 14),
                Size = new Size(392, 22),
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                AutoEllipsis = true
            });

            pnlInfo.Controls.Add(new Label
            {
                Text = scheme.IsCustomPack
                    ? "Thao tác này sẽ xóa bộ con trỏ khỏi thư mục bạn chọn."
                    : "Thao tác này sẽ gỡ scheme khỏi Windows Registry.",
                Location = new Point(16, 40),
                Size = new Size(392, 20),
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard
            });

            pnlInfo.Controls.Add(new Label
            {
                Text = "Thư mục chứa file: " + (folder ?? "(Không xác định)"),
                Location = new Point(16, 66),
                Size = new Size(392, 34),
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgCard
            });

            _chkDeleteFiles = new CheckBox
            {
                Text = safeToDelete
                    ? "Xóa luôn thư mục chứa file con trỏ trên ổ đĩa (sạch hoàn toàn)"
                    : "Không thể tự động xóa thư mục này để đảm bảo an toàn",
                Location = new Point(16, 108),
                Size = new Size(392, 24),
                Checked = safeToDelete,
                Enabled = safeToDelete,
                BackColor = UiTheme.BgCard,
                ForeColor = safeToDelete ? UiTheme.BtnDangerText : UiTheme.TextSecondary
            };
            pnlInfo.Controls.Add(_chkDeleteFiles);
            pnlInfo.ResumeLayout(false);

            var btnOk = new HandButton
            {
                Text = "Xóa",
                DialogResult = DialogResult.OK,
                Font = _fontBold,
                Location = new Point(256, 176),
                Size = new Size(90, 34)
            };
            UiTheme.StyleDangerSolidButton(btnOk, 11, UiTheme.BgForm);
            Controls.Add(btnOk);

            var btnCancel = new HandButton
            {
                Text = "Hủy",
                DialogResult = DialogResult.Cancel,
                Location = new Point(352, 176),
                Size = new Size(90, 34)
            };
            UiTheme.StyleSecondaryButton(btnCancel, 11, UiTheme.BgForm);
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _fontBold != null) _fontBold.Dispose();
            base.Dispose(disposing);
        }
    }
}
