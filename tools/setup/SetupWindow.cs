using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sofaside.Setup
{
    /// <summary>One page to install or remove, and after installing one more with a few choices.</summary>
    internal sealed class SetupWindow : Form
    {
        private static readonly Color Page = Color.FromArgb(14, 15, 18);
        private static readonly Color Bright = Color.FromArgb(243, 243, 245);
        private static readonly Color Muted = Color.FromArgb(166, 169, 179);

        private readonly bool _installs;
        private readonly Label _message;
        private readonly Label _folder;
        private readonly LinkLabel _change;
        private readonly CheckBox _withData;
        private readonly CheckBox _desktop;
        private readonly CheckBox _startup;
        private readonly CheckBox _updates;
        private readonly Panel _done;
        private readonly Button _button;
        private InstalledSofaside _place;
        private bool _isWorking;
        private bool _isInstalled;

        public SetupWindow(InstalledSofaside place, bool installs)
        {
            _place = place;
            _installs = installs;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = installs ? "Sofaside setup" : "Remove Sofaside";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Page;
            ForeColor = Bright;
            Font = new Font("Segoe UI", 10.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 326);

            Controls.Add(new PictureBox
            {
                Image = new Icon(Icon, 64, 64).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(40, 36), Size = new Size(56, 56),
            });
            Controls.Add(new Label
            {
                Text = "Sofaside", Font = new Font("Segoe UI Semibold", 22), AutoSize = true,
                Location = new Point(108, 40),
            });
            _message = new Label { ForeColor = Muted, Location = new Point(40, 114), Size = new Size(380, 62) };
            _folder = new Label
            {
                AutoEllipsis = true, Location = new Point(40, 186), Size = new Size(310, 24),
            };
            _change = new LinkLabel
            {
                Text = "Change", LinkColor = Bright, ActiveLinkColor = Muted, AutoSize = true,
                Location = new Point(362, 186),
            };
            _change.LinkClicked += delegate { ChooseFolder(); };
            _withData = Choice("Also delete my library and hours", 186);
            _desktop = Choice("Desktop shortcut", 146);
            _startup = Choice("Start with Windows", 176);
            _updates = Choice("Update automatically", 206);
            _done = new Panel { BackColor = Bright, Location = new Point(40, 230), Size = new Size(0, 4) };
            _button = new Button
            {
                FlatStyle = FlatStyle.Flat, BackColor = Bright, ForeColor = Page, Location = new Point(40, 252),
                Size = new Size(160, 42), Font = new Font("Segoe UI Semibold", 10.5f), Cursor = Cursors.Hand,
            };
            _button.FlatAppearance.BorderSize = 0;
            _button.Click += async delegate { await PressAsync(); };
            Controls.AddRange(new Control[]
            {
                _message, _folder, _change, _withData, _desktop, _startup, _updates, _done, _button,
            });
            AcceptButton = _button;
            ActiveControl = _button;
            _withData.Visible = !installs;
            Describe();
        }

        private static CheckBox Choice(string text, int top)
        {
            return new CheckBox { Text = text, AutoSize = true, Location = new Point(42, top), Visible = false };
        }

        private void Describe()
        {
            var isUpdate = _place.IsThere;
            _folder.Text = _place.Folder;
            _folder.Visible = _installs;
            _change.Visible = _installs && !isUpdate;
            _button.Text = !_installs ? "Remove" : isUpdate ? "Update" : "Install";
            _message.Text = !_installs ? "This removes the app. Your games stay installed."
                : isUpdate ? "This updates the Sofaside on this PC. Your library and hours stay."
                : InstalledSofaside.ReplacesAlcove
                    ? "Alcove is now called Sofaside. Your library and hours move along."
                : _place.NeedsPermission ? "Windows will ask for permission, because only administrators may change "
                    + "that folder."
                : "All your PC games in one place. It's installed just for you and takes about 150 MB.";
        }

        private void ChooseFolder()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Sofaside gets its own folder in the one you choose.";
                dialog.SelectedPath = Path.GetDirectoryName(_place.Folder);
                if (dialog.ShowDialog(this) != DialogResult.OK) { return; }
                try
                {
                    _place = InstalledSofaside.Inside(dialog.SelectedPath);
                    Describe();
                }
                catch (Exception problem)
                {
                    Explain(problem);
                }
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>A dark title bar. Older versions of Windows 10 just keep the light one.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            const int darkTitleBar = 20;
            var yes = 1;
            DwmSetWindowAttribute(Handle, darkTitleBar, ref yes, sizeof(int));
            base.OnHandleCreated(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            e.Cancel = _isWorking && e.CloseReason == CloseReason.UserClosing;
            if (!e.Cancel && _isInstalled) { TrySaveChoices(); }
            base.OnFormClosing(e);
        }

        private async Task PressAsync()
        {
            if (_isInstalled)
            {
                // Sofaside reads the choices when it opens.
                if (!TrySaveChoices()) { return; }
                _isInstalled = false;
                _place.Open();
                Close();
                return;
            }

            _isWorking = true;
            _button.Enabled = _change.Enabled = _withData.Enabled = false;
            _button.Text = _installs ? "Installing…" : "Removing…";
            var full = ClientSize.Width - (2 * _done.Left);
            var progress = new Progress<double>(part => _done.Width = (int)(full * part));
            var withData = _withData.Checked;
            var wasThere = _place.IsThere;
            try
            {
                if (_installs)
                {
                    await Task.Run(() => _place.Install(((IProgress<double>)progress).Report));
                    ShowChoices(wasThere);
                }
                else
                {
                    await Task.Run(() => _place.Remove(withData));
                    _message.Text = withData ? "Sofaside is gone."
                        : "Sofaside is gone. Your library is kept, in case you install it again.";
                    _withData.Visible = _button.Visible = false;
                }
            }
            catch (Exception problem)
            {
                Explain(problem);
                _button.Text = "Try again";
                _done.Width = 0;
                _change.Enabled = _withData.Enabled = true;
            }

            _button.Enabled = true;
            _isWorking = false;
        }

        private void Explain(Exception problem)
        {
            _message.Text = problem is SetupProblem ? problem.Message : "That didn't work: " + problem.Message;
        }

        /// <summary>After an update they show what was chosen before.</summary>
        private void ShowChoices(bool wasThere)
        {
            _isInstalled = true;
            _message.Text = "Sofaside is ready.";
            _message.Height = 24;
            _folder.Visible = _change.Visible = _done.Visible = false;
            _desktop.Checked = !wasThere || _place.HasDesktopShortcut;
            _startup.Checked = _place.StartsWithWindows;
            _updates.Checked = _place.UpdatesAutomatically;
            _desktop.Visible = _startup.Visible = _updates.Visible = true;
            _button.Text = "Open Sofaside";
            _button.Focus();
        }

        /// <summary>Antivirus or a company policy can forbid one of them. It can still be unticked.</summary>
        private bool TrySaveChoices()
        {
            try
            {
                _place.UpdatesAutomatically = _updates.Checked;
                _place.StartsWithWindows = _startup.Checked;
                _place.HasDesktopShortcut = _desktop.Checked;
                return true;
            }
            catch (Exception problem)
            {
                Explain(problem);
                return false;
            }
        }
    }
}
