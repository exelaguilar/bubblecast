using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Bubblecast;

[assembly: AssemblyTitle("Bubblecast Setup")]
[assembly: AssemblyProduct("Bubblecast Setup")]

internal static class BubblecastSetup
{
    private const string AppName = "Bubblecast";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Bubblecast";
    private const string ExitEventName = @"Local\Bubblecast.Receiver.Exit";
    private const int MoveFileDelayUntilReboot = 0x4;
    private static readonly string[] OwnedFileNames = { "Bubblecast.exe", "Uninstall Bubblecast.exe", "Bubblecast.ico" };

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool isUninstaller = String.Equals(Path.GetFileName(Application.ExecutablePath), "Uninstall Bubblecast.exe", StringComparison.OrdinalIgnoreCase);
        if (isUninstaller && (args.Length == 0 || String.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase)))
            Uninstall();
        else if (args.Length > 0 && String.Equals(args[0], "/uninstall", StringComparison.OrdinalIgnoreCase))
            RelayDialog.Inform(null, AppName + " Uninstall", "Run the installed Uninstall Bubblecast shortcut from the Start menu or Windows Settings.");
        else
            Application.Run(new InstallerForm());
    }

    private static string DefaultInstallDirectory()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);
    }

    private static void Install(string destination, bool createStartMenu, bool createDesktop, bool startAtSignIn, bool launchAfterInstall, Action<string, int> reportProgress)
    {
        destination = Path.GetFullPath(destination.Trim());
        ValidateInstallDestination(destination);
        Directory.CreateDirectory(destination);
        string appPath = Path.Combine(destination, "Bubblecast.exe");
        reportProgress("Checking for a running receiver…", 10);
        foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("Bubblecast"))
        {
            try
            {
                if (String.Equals(Path.GetFullPath(process.MainModule.FileName), appPath, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (EventWaitHandle exit = EventWaitHandle.OpenExisting(ExitEventName)) exit.Set();
                    }
                    catch (WaitHandleCannotBeOpenedException) { }
                    for (int attempt = 0; attempt < 30 && !process.HasExited; attempt++)
                    {
                        process.WaitForExit(500);
                        reportProgress("Asking Bubblecast to close before updating…", 10 + attempt * 2);
                    }
                    if (!process.HasExited)
                        throw new InvalidOperationException("Bubblecast is still running. Close it from the notification area, then choose Retry to continue the update.");
                }
            }
            catch (InvalidOperationException) { throw; }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Setup could not verify the running receiver. Close any running Bubblecast app and retry so the installed file is not replaced while it is in use.", ex);
            }
            finally { process.Dispose(); }
        }
        reportProgress("Staging the new app safely…", 75);
        string stagedAppPath = appPath + ".new";
        string backupPath = appPath + ".previous";
        try
        {
            if (File.Exists(stagedAppPath)) File.Delete(stagedAppPath);
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("BubblecastSetup.Payload.exe"))
            {
                if (payload == null) throw new InvalidOperationException("The embedded app payload is missing.");
                using (FileStream output = File.Create(stagedAppPath)) payload.CopyTo(output);
            }
            if (File.Exists(appPath))
            {
                ClearReadOnly(appPath);
                ClearReadOnly(backupPath);
                if (File.Exists(backupPath)) File.Delete(backupPath);
                File.Replace(stagedAppPath, appPath, backupPath);
                if (File.Exists(backupPath)) File.Delete(backupPath);
            }
            else File.Move(stagedAppPath, appPath);
        }
        catch (Exception ex)
        {
            try { if (File.Exists(stagedAppPath)) File.Delete(stagedAppPath); } catch { }
            throw new IOException("The app could not be replaced safely. Close Bubblecast and retry. " + ex.Message, ex);
        }

        reportProgress("Creating shortcuts and registration…", 85);
        string uninstallPath = Path.Combine(destination, "Uninstall Bubblecast.exe");
        // File.Copy keeps the source's attributes, so a read-only downloaded Setup would leave a read-only
        // uninstaller that the next update can't overwrite. Clear the flag on both sides of the copy.
        ClearReadOnly(uninstallPath);
        File.Copy(Application.ExecutablePath, uninstallPath, true);
        ClearReadOnly(uninstallPath);
        string iconPath = Path.Combine(destination, "Bubblecast.ico");
        ClearReadOnly(iconPath);
        using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bubblecast.AppIcon.ico"))
        {
            if (icon != null)
                using (FileStream output = File.Create(iconPath)) icon.CopyTo(output);
        }

        string menuDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName);
        if (createStartMenu)
        {
            Directory.CreateDirectory(menuDirectory);
            CreateShortcut(Path.Combine(menuDirectory, AppName + ".lnk"), appPath, destination, "Open Bubblecast");
            CreateShortcut(Path.Combine(menuDirectory, "Uninstall Bubblecast.lnk"), uninstallPath, destination, "Uninstall Bubblecast", "/uninstall");
        }
        else
        {
            DeleteShortcut(Path.Combine(menuDirectory, AppName + ".lnk"));
            DeleteShortcut(Path.Combine(menuDirectory, "Uninstall Bubblecast.lnk"));
            RemoveDirectoryIfEmpty(menuDirectory);
        }
        string desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), AppName + ".lnk");
        if (createDesktop) CreateShortcut(desktopPath, appPath, destination, "Open Bubblecast");
        else DeleteShortcut(desktopPath);

        using (RegistryKey key = Registry.LocalMachine.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", AppName);
            key.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
            key.SetValue("Publisher", AppName);
            key.SetValue("InstallLocation", destination);
            key.SetValue("DisplayIcon", appPath + ",0");
            key.SetValue("UninstallString", "\"" + uninstallPath + "\" /uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        reportProgress("Finishing setup…", 95);
        LaunchAsInteractiveUser(appPath, SetupLaunch.Arguments(startAtSignIn, launchAfterInstall));
        reportProgress("Installation complete.", 100);
    }

    /// <summary>Removes the read-only attribute, if the file exists and has it.</summary>
    private static void ClearReadOnly(string path)
    {
        if (!File.Exists(path)) return;
        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
    }

    private static void DeleteShortcut(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static void RemoveDirectoryIfEmpty(string path)
    {
        if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0) Directory.Delete(path);
    }

    private static void LaunchAsInteractiveUser(string target, string arguments)
    {
        Type shellType = Type.GetTypeFromProgID("Shell.Application");
        if (shellType == null) throw new InvalidOperationException("Windows Explorer could not be reached to start the app in the signed-in user's session.");
        object shell = Activator.CreateInstance(shellType);
        try { shellType.InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, shell, new object[] { target, arguments, Path.GetDirectoryName(target), "open", 1 }); }
        finally { if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
    }

    private static void ValidateInstallDestination(string destination)
    {
        string full = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string root = Path.GetPathRoot(Path.GetFullPath(destination)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (String.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a folder below the drive root for Bubblecast.");

        string programFiles = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!full.StartsWith(programFiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a dedicated installation folder under Program Files. Elevated uninstallers must not run from a user-writable location.");

        Environment.SpecialFolder[] protectedFolders = {
            Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.Programs, Environment.SpecialFolder.Startup,
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.Windows
        };
        foreach (Environment.SpecialFolder folder in protectedFolders)
        {
            string protectedPath = Environment.GetFolderPath(folder);
            if (!String.IsNullOrEmpty(protectedPath) && String.Equals(full, Path.GetFullPath(protectedPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose a dedicated folder for Bubblecast instead of a Windows or profile folder.");
        }

        if (!Directory.Exists(full)) return;
        string[] entries = Directory.GetFileSystemEntries(full);
        bool containsOwnedFile = OwnedFileNames.Any(name => File.Exists(Path.Combine(full, name)));
        if (entries.Length > 0 && !containsOwnedFile)
            throw new InvalidOperationException("The selected folder is not empty and does not contain an existing Bubblecast installation. Choose an empty dedicated folder.");
    }

    private static void CreateShortcut(string path, string target, string workingDirectory, string description, string arguments = "")
    {
        ShellShortcut.Write(path, target, workingDirectory, description, arguments, target + ",0");
    }

    private static void Uninstall()
    {
        string installDirectory = Path.GetDirectoryName(Application.ExecutablePath);
        string registeredDirectory;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(UninstallKey))
            registeredDirectory = key == null ? null : key.GetValue("InstallLocation") as string;
        if (String.IsNullOrEmpty(registeredDirectory) ||
            !String.Equals(Path.GetFullPath(registeredDirectory), Path.GetFullPath(installDirectory), StringComparison.OrdinalIgnoreCase))
        {
            RelayDialog.Inform(null, "Uninstall stopped", "The installed location could not be verified. No files were removed.");
            return;
        }
        string appPath = Path.Combine(installDirectory, "Bubblecast.exe");
        bool remove = RelayDialog.Confirm(null, "Remove Bubblecast from this PC?", "Your pairing token and notification settings in your Windows profile will be kept.", "Remove", "Keep", true);
        if (!remove) return;

        foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("Bubblecast"))
        {
            try
            {
                if (String.Equals(Path.GetFullPath(process.MainModule.FileName), Path.GetFullPath(appPath), StringComparison.OrdinalIgnoreCase))
                {
                    RelayDialog.Inform(null, "Bubblecast is running", "Exit Bubblecast from its notification-area icon, then run Uninstall again.");
                    return;
                }
            }
            catch { }
            finally { process.Dispose(); }
        }

        try { LaunchAsInteractiveUser(appPath, "--set-startup=off"); }
        catch (Exception ex)
        {
            RelayDialog.Inform(null, "Uninstall stopped", "The signed-in user's startup shortcut could not be removed safely. No files were removed. " + ex.Message);
            return;
        }
        string menuDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName);
        DeleteShortcut(Path.Combine(menuDirectory, AppName + ".lnk"));
        DeleteShortcut(Path.Combine(menuDirectory, "Uninstall Bubblecast.lnk"));
        RemoveDirectoryIfEmpty(menuDirectory);
        Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);

        foreach (string name in OwnedFileNames)
        {
            string file = Path.Combine(installDirectory, name);
            if (!File.Exists(file)) continue;
            if (String.Equals(file, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                MoveFileEx(file, null, MoveFileDelayUntilReboot);
            else
                try { ClearReadOnly(file); File.Delete(file); } catch { MoveFileEx(file, null, MoveFileDelayUntilReboot); }
        }
        try { Directory.Delete(installDirectory, false); } catch { }
        RelayDialog.Inform(null, "Bubblecast has been removed", "Windows will clear the running uninstaller file the next time the PC restarts.");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existingName, string newName, int flags);

    // ───────────────────────────── Setup window ─────────────────────────────
    // Built from the same tokens, header, cards and footer as the receiver's Settings window
    // (windows/shared/BubblecastUi.cs), compiled into both executables.

    private sealed class InstallerForm : Form
    {
        private readonly UiFonts _fonts;
        private readonly Panel _header;
        private readonly Panel _footer;
        private readonly TableLayoutPanel _body;
        private readonly TextBox _folder;
        private readonly Label _progressLabel;
        private readonly ProgressLine _progress;
        private readonly RelayButton _installButton;
        private readonly RelayButton _cancelButton;
        private readonly RelayButton _browseButton;
        private readonly RelaySwitch _startMenu;
        private readonly RelaySwitch _desktop;
        private readonly RelaySwitch _startup;
        private readonly RelaySwitch _launch;
        private readonly CardPanel _failure;
        private readonly Label _failureTitle;
        private readonly Label _failureMessage;
        private RelayPalette _palette;
        private bool _installing;
        private bool _failed;

        public InstallerForm()
        {
            _fonts = new UiFonts();
            Text = AppName + " Setup";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = _fonts.Body;
            Icon = BrandAssets.AppIcon(Size.Empty) ?? Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            ClientSize = new Size(600, 640);

            // Header: identical to the receiver's, with the Setup version in the badge position.
            BadgeLabel badge = new BadgeLabel { Text = "Setup · " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3), Font = _fonts.SecondaryStrong, Tone = StatusTone.Neutral };
            _header = UiLayout.Header(_fonts, BrandAssets.Mark(UiPaint.Px(UiSize.Logo)) ?? Icon.ToBitmap(), "Private LAN notifications from your Mac VM", badge);

            // Body: the failure notice (hidden until needed) and two cards, scrolling if the screen is short.
            SlimScrollPanel scroll = new SlimScrollPanel { Dock = DockStyle.Fill };
            _body = UiLayout.NewStack();
            _body.Padding = new Padding(UiSpace.S24, UiSpace.S16, UiSpace.S24, 0);
            scroll.Content = _body;

            _failure = new CardPanel { Tone = StatusTone.Destructive, Visible = false, Padding = new Padding(UiSpace.S16, UiSpace.S12, UiSpace.S16, UiSpace.S12) };
            _failureTitle = UiLayout.MakeText("Installation couldn't finish", UiRole.Body, _fonts.BodyStrong, new Padding(0, 0, 0, UiSpace.S4));
            _failureMessage = UiLayout.MakeText("", UiRole.Body, _fonts.Body, Padding.Empty);
            _failureMessage.AccessibleName = "Setup error";
            UiLayout.AddRow(_failure, _failureTitle);
            UiLayout.AddRow(_failure, _failureMessage);
            UiLayout.AddRow(_body, _failure);

            CardPanel location = UiLayout.NewCard("Install location", "Choose where " + AppName + " will be installed.", _fonts);
            _folder = new TextBox { Text = DefaultInstallDirectory(), AccessibleName = "Install folder" };
            _browseButton = new RelayButton("Browse", ButtonKind.Secondary) { AccessibleName = "Choose the install folder" };
            _browseButton.Click += delegate { BrowseForFolder(); };
            UiLayout.AddRow(location, UiLayout.InlineRow(new FieldHost(_folder, 1), _browseButton));
            UiLayout.AddHelp(location, "Use a dedicated folder under Program Files. Updates close a running " + AppName + " and replace it in place. No firewall rule is added.", _fonts);
            UiLayout.AddRow(_body, location);

            CardPanel options = UiLayout.NewCard("Shortcuts and startup", "Choose shortcuts and what happens when you sign in.", _fonts);
            _startMenu = new RelaySwitch { Checked = true };
            _desktop = new RelaySwitch { Checked = false };
            _startup = new RelaySwitch { Checked = true };
            _launch = new RelaySwitch { Checked = true };
            UiLayout.AddRow(options, UiLayout.ActionRow("Start menu shortcuts", "Add app and uninstall links to Start.", _startMenu, _fonts));
            UiLayout.AddSeparator(options);
            UiLayout.AddRow(options, UiLayout.ActionRow("Desktop shortcut", "Add an app shortcut to the desktop.", _desktop, _fonts));
            UiLayout.AddSeparator(options);
            UiLayout.AddRow(options, UiLayout.ActionRow("Start at sign-in", "Start quietly in the notification area.", _startup, _fonts));
            UiLayout.AddSeparator(options);
            UiLayout.AddRow(options, UiLayout.ActionRow("Open Settings after setup", "Show the pairing details when setup finishes.", _launch, _fonts));
            UiLayout.AddRow(_body, options);

            // Footer: progress on the left, Cancel and Install side by side on the right, always visible.
            TableLayoutPanel status = UiLayout.NewStack();
            status.Margin = new Padding(0, 0, UiSpace.S16, 0);
            _progressLabel = new Label { Text = "Ready to install", AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Height = _fonts.Body.Height + 2, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, Margin = Padding.Empty, Tag = UiRole.Body, AccessibleName = "Setup status" };
            _progress = new ProgressLine { Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, Margin = new Padding(0, UiSpace.S8, 0, 0), AccessibleName = "Setup progress" };
            UiLayout.AddRow(status, _progressLabel);
            UiLayout.AddRow(status, _progress);
            _cancelButton = new RelayButton("Cancel", ButtonKind.Secondary);
            _installButton = new RelayButton("Install", ButtonKind.Primary) { Glyph = ButtonGlyph.Download };
            _footer = UiLayout.Footer(status, _cancelButton, _installButton);

            Controls.Add(scroll);
            Controls.Add(_header);
            Controls.Add(_footer);
            AcceptButton = _installButton;
            CancelButton = _cancelButton;

            // Setup runs modelessly (Application.Run), where a button's DialogResult does not close the
            // window. Close explicitly. The FormClosing guard still blocks closing during an install.
            _cancelButton.Click += delegate { Close(); };
            _installButton.Click += delegate { StartInstall(); };
            FormClosing += delegate(object sender, FormClosingEventArgs args) { if (_installing) args.Cancel = true; };
            Disposed += delegate { _fonts.Dispose(); };

            // Fit the window to its content after DPI scaling, but never taller than the screen's work
            // area: the cards scroll and the header and footer stay put.
            Load += delegate { FitToContent(true); };
            Shown += delegate
            {
                ApplyTheme(RelayPalette.Current());
                _folder.Select(_folder.TextLength, 0);
                _installButton.Focus();
            };

            ApplyTheme(RelayPalette.Current());
            UiLayout.FollowSystemTheme(this, ApplyTheme);
        }

        private void FitToContent(bool center)
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int chrome = Height - ClientSize.Height;
            int wanted = _header.Height + _footer.Height + _body.GetPreferredSize(new Size(ClientSize.Width, 0)).Height;
            ClientSize = new Size(ClientSize.Width, Math.Min(wanted, area.Height - chrome));
            if (center) Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }

        private void BrowseForFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose where to install " + AppName;
                string selected = Path.GetDirectoryName(_folder.Text);
                dialog.SelectedPath = Directory.Exists(selected) ? selected : DefaultInstallDirectory();
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _folder.Text = String.Equals(Path.GetFileName(dialog.SelectedPath), AppName, StringComparison.OrdinalIgnoreCase)
                        ? dialog.SelectedPath
                        : Path.Combine(dialog.SelectedPath, AppName);
            }
        }

        private void StartInstall()
        {
            if (_installing) return;
            _installing = true;
            _failed = false;
            _failure.Visible = false;
            SetInputsEnabled(false);
            _progress.Value = 0;
            _progressLabel.Text = "Starting…";
            UpdateStatusColor();
            string destination = _folder.Text;
            bool createStartMenu = _startMenu.Checked;
            bool createDesktop = _desktop.Checked;
            bool startAtSignIn = _startup.Checked;
            bool launchAfterInstall = _launch.Checked;
            Task.Run(delegate
            {
                try
                {
                    Install(destination, createStartMenu, createDesktop, startAtSignIn, launchAfterInstall,
                        delegate(string message, int value)
                        {
                            PostToUi(delegate { _progressLabel.Text = message; _progress.Value = value; });
                        });
                    PostToUi(delegate
                    {
                        // Clear the in-progress guard first, or FormClosing cancels this Close().
                        _installing = false;
                        _progress.Value = 100;
                        _progressLabel.Text = "Installation complete.";
                        Close();
                    });
                }
                catch (Exception ex)
                {
                    PostToUi(delegate
                    {
                        _installing = false;
                        ShowFailure(ex.Message);
                    });
                }
            });
        }

        /// <summary>Shows why setup stopped in a notice above the cards and offers Retry.</summary>
        private void ShowFailure(string message)
        {
            _failed = true;
            SetInputsEnabled(true);
            _installButton.Text = "Retry";
            _progressLabel.Text = "Fix the issue above, then choose Retry.";
            _failureMessage.Text = message;
            _failure.Visible = true;
            UpdateStatusColor();
            FitToContent(false);
            _installButton.Focus();
        }

        private void PostToUi(Action action)
        {
            try
            {
                if (!IsDisposed && IsHandleCreated) BeginInvoke(action);
            }
            catch (InvalidOperationException) { }
        }

        private void SetInputsEnabled(bool enabled)
        {
            foreach (Control control in new Control[] { _folder, _browseButton, _startMenu, _desktop, _startup, _launch, _installButton, _cancelButton })
                control.Enabled = enabled;
        }

        private void UpdateStatusColor()
        {
            if (_palette == null) return;
            _progressLabel.ForeColor = _failed ? _palette.Destructive : _palette.Foreground;
            _failureTitle.ForeColor = _palette.Destructive;
        }

        private void ApplyTheme(RelayPalette palette)
        {
            _palette = palette;
            UiLayout.ApplyTheme(this, palette);
            UpdateStatusColor();
        }
    }

}
