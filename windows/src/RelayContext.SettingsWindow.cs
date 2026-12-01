using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Bubblecast
{
    // The Settings window. Shared controls, tokens and layout helpers are in windows/shared/BubblecastUi.cs.
    internal sealed partial class RelayContext
    {
        private Form BuildSettingsWindow()
        {
            UiFonts fonts = new UiFonts();

            Form form = new Form();
            form.Text = "Bubblecast";
            form.Icon = BrandAssets.AppIcon(Size.Empty) ?? _tray.Icon;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.FormBorderStyle = FormBorderStyle.Sizable;
            form.MaximizeBox = true;
            form.MinimizeBox = false;
            form.AutoScaleDimensions = new SizeF(96F, 96F);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Font = fonts.Body;
            // Wide enough for Pairing and Notifications side by side, so the default view needs no scrolling.
            form.ClientSize = new Size(1120, 820);
            form.MinimumSize = new Size(680, 520);
            form.Load += delegate
            {
                // Keep the DPI-scaled window inside the screen's working area, then center it.
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
                form.Location = new Point(area.Left + (area.Width - form.Width) / 2, area.Top + (area.Height - form.Height) / 2);
            };

            // ── Header: identity, page switch and live pairing badge (always visible) ──
            BadgeLabel pairing = new BadgeLabel { Name = "PairingText", Font = fonts.SecondaryStrong, AccessibleName = "Mac pairing status" };
            pairing.Text = GetPairingStatusText();
            pairing.Tone = GetPairingTone();
            _pairingLabel = pairing;
            SegmentedControl pages = new SegmentedControl(fonts.Body, "This PC", "Mac") { AccessibleName = "Settings page" };
            Panel header = UiLayout.Header(fonts, BrandAssets.Mark(UiPaint.Px(UiSize.Logo)) ?? _tray.Icon.ToBitmap(),
                "Private LAN notifications from your Mac VM", pages, pairing);

            // ── Pairing card: everything the Mac needs, above the fold ──
            CardPanel pairingCard = UiLayout.NewCard("Pairing", "Bubblecast on the Mac can find this PC on your network. Paste the pairing token there.", fonts);

            string addressText = NetworkAddresses.DescribeLocalIPv4();
            int addressLines = Math.Max(1, addressText.Split('\n').Length);
            TextBox ips = new TextBox
            {
                ReadOnly = true,
                Multiline = true,
                WordWrap = false,
                ScrollBars = addressLines > 12 ? ScrollBars.Vertical : ScrollBars.None,
                Text = addressText,
                AccessibleName = "This PC network addresses"
            };
            UiLayout.AddLabel(pairingCard, "This PC's address", fonts);
            UiLayout.AddRow(pairingCard, new FieldHost(ips, Math.Min(addressLines, 12)));
            NativeTheme.FollowAppTheme(ips);
            UiLayout.AddHelp(pairingCard, "Adapters with a default gateway are listed first as likely LAN addresses.", fonts);

            TextBox tokenBox = new TextBox { ReadOnly = true, UseSystemPasswordChar = true, Text = _token, Font = fonts.Mono, AccessibleName = "Pairing token" };
            RelayButton showToken = new RelayButton("Show", ButtonKind.Secondary) { AccessibleName = "Show or hide the pairing token" };
            showToken.Click += delegate
            {
                tokenBox.UseSystemPasswordChar = !tokenBox.UseSystemPasswordChar;
                showToken.Text = tokenBox.UseSystemPasswordChar ? "Show" : "Hide";
            };

            RelayButton copy = new RelayButton("Copy", ButtonKind.Secondary) { AccessibleName = "Copy pairing token" };
            System.Windows.Forms.Timer copyResetTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            copyResetTimer.Tick += delegate { copyResetTimer.Stop(); copy.Text = "Copy"; };
            string clipboardTokenToClear = null;
            System.Windows.Forms.Timer clearTokenTimer = new System.Windows.Forms.Timer { Interval = 60000 };
            clearTokenTimer.Tick += delegate
            {
                clearTokenTimer.Stop();
                try
                {
                    if (!String.IsNullOrEmpty(clipboardTokenToClear) && Clipboard.ContainsText() &&
                        String.Equals(Clipboard.GetText(), clipboardTokenToClear, StringComparison.Ordinal))
                        Clipboard.Clear();
                }
                catch (ExternalException) { }
                clipboardTokenToClear = null;
            };
            copy.Click += delegate
            {
                try
                {
                    DataObject tokenData = new DataObject();
                    tokenData.SetText(_token);
                    tokenData.SetData("ExcludeClipboardContentFromMonitorProcessing", true);
                    Clipboard.SetDataObject(tokenData, true);
                    clipboardTokenToClear = _token;
                    clearTokenTimer.Stop();
                    clearTokenTimer.Start();
                    copy.Text = "Copied";
                    copyResetTimer.Stop();
                    copyResetTimer.Start();
                }
                catch (ExternalException)
                {
                    UiToast.Show(form, "The clipboard is busy. Try copying the pairing token again.", StatusTone.Warning);
                }
            };
            UiLayout.AddLabel(pairingCard, "Pairing token", fonts);
            UiLayout.AddRow(pairingCard, UiLayout.InlineRow(new FieldHost(tokenBox, 1), showToken, copy));
            UiLayout.AddHelp(pairingCard, "Keep this private. The Mac signs every request with it. Copies clear from the clipboard after one minute.", fonts);

            TextBox tlsFingerprint = new TextBox { Text = _tlsFingerprint, ReadOnly = true, Font = fonts.Mono, AccessibleName = "TLS certificate SHA-256 fingerprint" };
            RelayButton copyFingerprint = new RelayButton("Copy", ButtonKind.Secondary) { AccessibleName = "Copy TLS certificate fingerprint" };
            System.Windows.Forms.Timer fingerprintResetTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            fingerprintResetTimer.Tick += delegate { fingerprintResetTimer.Stop(); copyFingerprint.Text = "Copy"; };
            copyFingerprint.Click += delegate
            {
                try
                {
                    Clipboard.SetText(_tlsFingerprint);
                    copyFingerprint.Text = "Copied";
                    fingerprintResetTimer.Stop();
                    fingerprintResetTimer.Start();
                }
                catch (ExternalException) { UiToast.Show(form, "The clipboard is busy. Try copying the TLS fingerprint again.", StatusTone.Warning); }
            };
            UiLayout.AddLabel(pairingCard, "TLS certificate fingerprint", fonts);
            UiLayout.AddRow(pairingCard, UiLayout.InlineRow(new FieldHost(tlsFingerprint, 1), copyFingerprint));
            UiLayout.AddHelp(pairingCard, "SHA-256. The Mac learns this when you first save with TLS on (port 8766); check that both show the same value.", fonts);

            UiLayout.AddSeparator(pairingCard);
            RelayButton openMac = new RelayButton("Open Mac desktop", ButtonKind.Secondary, true) { AccessibleName = "Open Mac Remote Desktop" };
            openMac.Click += delegate { OpenMacDesktop(); };
            UiLayout.AddRow(pairingCard, UiLayout.ActionRow("Mac Remote Desktop", "Connects to the last Mac relay IP on port 3390, or to the override in Advanced.", openMac, fonts));

            // ── Notifications card: routine choices ──
            CardPanel notifyCard = UiLayout.NewCard("Notifications", "Stored for this Windows account; changes apply when you save. Previews may appear in Windows notification history.", fonts);

            RelaySwitch quietHours = new RelaySwitch { Checked = _quietHoursEnabled };
            UiLayout.AddRow(notifyCard, UiLayout.ActionRow("Quiet hours", "Suppress notifications during these hours. Messages are not queued.", quietHours, fonts));

            TextBox quietStart = new TextBox { Text = QuietHoursText.Format(_quietHoursStart), MaxLength = 8, TextAlign = HorizontalAlignment.Center, AccessibleName = "Quiet hours start, such as 10:00 PM" };
            TextBox quietEnd = new TextBox { Text = QuietHoursText.Format(_quietHoursEnd), MaxLength = 8, TextAlign = HorizontalAlignment.Center, AccessibleName = "Quiet hours end, such as 7:00 AM" };
            TableLayoutPanel quietRow = new TableLayoutPanel { ColumnCount = 5, RowCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
            for (int column = 0; column < 4; column++) quietRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            quietRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            quietRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label fromLabel = UiLayout.MakeText("From", UiRole.Muted, fonts.Body, new Padding(0, 0, UiSpace.S8, 0));
            Label untilLabel = UiLayout.MakeText("until", UiRole.Muted, fonts.Body, new Padding(UiSpace.S12, 0, UiSpace.S8, 0));
            fromLabel.Anchor = AnchorStyles.Left;
            untilLabel.Anchor = AnchorStyles.Left;
            FieldHost quietStartHost = new FieldHost(quietStart, 1) { PreferredWidth = 104, Anchor = AnchorStyles.Left };
            FieldHost quietEndHost = new FieldHost(quietEnd, 1) { PreferredWidth = 104, Anchor = AnchorStyles.Left };
            quietRow.Controls.Add(fromLabel, 0, 0);
            quietRow.Controls.Add(quietStartHost, 1, 0);
            quietRow.Controls.Add(untilLabel, 2, 0);
            quietRow.Controls.Add(quietEndHost, 3, 0);
            UiLayout.AddRow(notifyCard, quietRow);
            UiLayout.AddHelp(notifyCard, "On this PC's clock. For overnight quiet hours, set From later than until.", fonts);

            UiLayout.AddSeparator(notifyCard);
            // The muted list grows with its content (3–20 lines) and the page scrolls instead, so it normally needs no scroll bar of its
            // own; only a list longer than 20 lines gets a (native, theme-matched) one.
            const int mutedMinimumLines = 3;
            const int mutedMaximumLines = 20;
            int mutedLineCount = _mutedSenders.Split('\n').Length;
            TextBox mutedSenders = new TextBox
            {
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = mutedLineCount > mutedMaximumLines ? ScrollBars.Vertical : ScrollBars.None,
                Text = _mutedSenders,
                AccessibleName = "Muted sender names"
            };
            FieldHost mutedHost = new FieldHost(mutedSenders, Math.Min(Math.Max(mutedLineCount, mutedMinimumLines), mutedMaximumLines));
            mutedSenders.TextChanged += delegate
            {
                int lines = mutedSenders.Lines.Length;
                mutedHost.VisibleLines = Math.Min(Math.Max(lines, mutedMinimumLines), mutedMaximumLines);
                if (lines > mutedMaximumLines && mutedSenders.ScrollBars != ScrollBars.Vertical)
                    mutedSenders.ScrollBars = ScrollBars.Vertical;
            };
            NativeTheme.FollowAppTheme(mutedSenders);
            UiLayout.AddLabel(notifyCard, "Muted contacts", fonts);
            UiLayout.AddRow(notifyCard, mutedHost);
            UiLayout.AddHelp(notifyCard, "One name per line. A name must exactly match the sender shown in alerts.", fonts);

            UiLayout.AddSeparator(notifyCard);
            RelaySwitch startup = new RelaySwitch { Checked = StartupShortcut.Exists() };
            EventHandler startupChanged = null;
            startupChanged = delegate
            {
                try { StartupShortcut.SetEnabled(startup.Checked); }
                catch (Exception ex)
                {
                    UiToast.Show(form, "Couldn't update the sign-in setting: " + ex.Message, StatusTone.Destructive);
                    startup.CheckedChanged -= startupChanged;
                    startup.Checked = !startup.Checked;
                    startup.CheckedChanged += startupChanged;
                }
            };
            startup.CheckedChanged += startupChanged;
            UiLayout.AddRow(notifyCard, UiLayout.ActionRow("Start when I sign in to Windows", "Opens quietly in the notification area. Applies immediately.", startup, fonts));
            UiLayout.AddSeparator(notifyCard);
            RelaySwitch macQuietAlert = new RelaySwitch { Checked = _macQuietAlertEnabled };
            UiLayout.AddRow(notifyCard, UiLayout.ActionRow("Alert me when the Mac goes quiet", "One notice if the Mac stops checking in for 5 minutes, and one when it's back.", macQuietAlert, fonts));

            // ── Advanced: infrequent maintenance and diagnostics, collapsed by default ──
            CardPanel advancedCard = new CardPanel { Padding = new Padding(UiSpace.S8), Margin = new Padding(0, 0, 0, UiSpace.S16) };
            DisclosureButton advancedToggle = new DisclosureButton("Advanced", "Appearance, discovery, Remote Desktop override, listen address, allowlist, token rotation, and diagnostics", fonts.BodyStrong, fonts.Secondary);
            TableLayoutPanel advancedBody = UiLayout.NewStack();
            advancedBody.Padding = new Padding(UiSpace.S12, 0, UiSpace.S12, UiSpace.S4);
            advancedBody.Visible = false;
            Action<bool> setAdvancedExpanded = delegate(bool expanded)
            {
                advancedBody.Visible = expanded;
                advancedToggle.Expanded = expanded;
            };
            advancedToggle.Click += delegate { setAdvancedExpanded(!advancedBody.Visible); };
            UiLayout.AddRow(advancedCard, advancedToggle);
            UiLayout.AddRow(advancedCard, advancedBody);

            UiLayout.AddSeparator(advancedBody);
            SegmentedControl appearance = new SegmentedControl(fonts.Body, "System", "Light", "Dark") { AccessibleName = "Appearance" };
            appearance.SelectedIndex = (int)ThemePreference.Load();
            appearance.SelectedIndexChanged += delegate
            {
                try
                {
                    ThemePreference.Save((ThemeChoice)appearance.SelectedIndex);
                    UiLayout.ApplyTheme(form, RelayPalette.Current());
                }
                catch (Exception ex) { UiToast.Show(form, "Couldn't save the appearance: " + ex.Message, StatusTone.Destructive); }
            };
            UiLayout.AddRow(advancedBody, UiLayout.ActionRow("Appearance", "Follow Windows, or always use light or dark. Applies immediately.", appearance, fonts));

            UiLayout.AddSeparator(advancedBody);
            TextBox rdpTarget = new TextBox { Text = _macRdpTarget, AccessibleName = "Mac Remote Desktop address" };
            FieldHost rdpTargetHost = new FieldHost(rdpTarget, 1);
            UiLayout.AddLabel(advancedBody, "Mac Remote Desktop address", fonts);
            UiLayout.AddRow(advancedBody, rdpTargetHost);
            UiLayout.AddHelp(advancedBody, "Optional, such as mac-vm.local:3390. Leave blank to use the current Mac relay IP on port 3390.", fonts);

            UiLayout.AddSeparator(advancedBody);
            RelaySwitch discoverable = new RelaySwitch { Checked = _discoverable };
            UiLayout.AddRow(advancedBody, UiLayout.ActionRow("Let the Mac find this PC", "Announces \"" + ServiceAnnouncer.InstanceName + "\" on the local network so the Mac can pair without typing an address.", discoverable, fonts));

            UiLayout.AddSeparator(advancedBody);
            TextBox listenAddress = new TextBox { Text = _listenAddress, AccessibleName = "Listen address" };
            FieldHost listenAddressHost = new FieldHost(listenAddress, 1);
            UiLayout.AddLabel(advancedBody, "Listen address", fonts);
            UiLayout.AddRow(advancedBody, listenAddressHost);
            UiLayout.AddHelp(advancedBody, "Leave blank to listen on every network adapter. Enter one of this PC's IPv4 addresses to accept connections only there, for example to ignore VPN and virtual adapters.", fonts);

            UiLayout.AddSeparator(advancedBody);
            RelaySwitch clickOpensMac = new RelaySwitch { Checked = _clickOpensMacDesktop };
            UiLayout.AddRow(advancedBody, UiLayout.ActionRow("Clicking a notification opens the Mac", "Opens Remote Desktop to the Mac instead of Settings.", clickOpensMac, fonts));

            UiLayout.AddSeparator(advancedBody);
            RelaySwitch allowPairedMacOnly = new RelaySwitch { Checked = _onlyAcceptPairedMacAddress, AccessibleName = "Restrict requests to the paired Mac IP address" };
            UiLayout.AddRow(advancedBody, UiLayout.ActionRow("Only accept requests from the paired Mac IP", "Uses the last Mac IP that sent a signed request. Applies when you save.", allowPairedMacOnly, fonts));

            UiLayout.AddSeparator(advancedBody);
            RelayButton rotateToken = new RelayButton("Generate new token", ButtonKind.Secondary, true) { AccessibleName = "Generate a new pairing token" };
            rotateToken.Click += delegate
            {
                if (!RelayDialog.Confirm(form, "Generate a new pairing token?",
                    "The Mac must be updated with the new token before notifications can continue.",
                    "Generate new token", "Cancel", true))
                    return;
                try
                {
                    RotatePairingToken();
                    tokenBox.Text = _token;
                    QueueStatus("Pairing token changed. Update the Mac token to restore notifications.");
                }
                catch (Exception ex)
                {
                    UiToast.Show(form, "Couldn't generate a new pairing token: " + ex.Message, StatusTone.Destructive);
                }
            };
            UiLayout.AddRow(advancedBody, UiLayout.ActionRow("Rotate pairing token", "Replaces the token immediately. Notifications stop until the Mac has the new token.", rotateToken, fonts));

            UiLayout.AddSeparator(advancedBody);
            Label metrics = UiLayout.MakeText(GetMetricsText(), UiRole.Muted, fonts.Secondary, Padding.Empty);
            metrics.Name = "MetricsText";
            metrics.AccessibleName = "Notification and health metrics";
            _metricsLabel = metrics;
            RelayButton diagnostics = new RelayButton("Copy privacy-safe diagnostics", ButtonKind.Secondary, true);
            diagnostics.Click += delegate
            {
                try
                {
                    Clipboard.SetText(GetDiagnosticsText());
                    UiToast.Show(form, "Privacy-safe diagnostics copied.", StatusTone.Success);
                }
                catch (ExternalException)
                {
                    UiToast.Show(form, "The clipboard is busy. Try copying diagnostics again.", StatusTone.Warning);
                }
            };
            TableLayoutPanel diagnosticsRow = UiLayout.ActionRow("Diagnostics", "Copies exclude the pairing token, addresses, sender names, and message text.", diagnostics, fonts);
            UiLayout.AddRow(advancedBody, diagnosticsRow);
            metrics.Margin = new Padding(0, 0, 0, UiSpace.S12);
            UiLayout.AddRow(advancedBody, metrics);

            // ── Mac page: the Mac's notification settings, shared both ways (RelayContext.SharedSettings.cs) ──
            SharedSettings sharedAtOpen = CurrentSharedSettings() ?? new SharedSettings();
            bool applyingShared = false;
            CardPanel showCard = UiLayout.NewCard("What alerts show", "Chosen on the Mac before anything is sent, so turning these off keeps the text off the network too.", fonts);
            RelaySwitch macNames = new RelaySwitch();
            UiLayout.AddRow(showCard, UiLayout.ActionRow("Sender contact name", "The Mac looks up the sender in its Contacts.", macNames, fonts));
            UiLayout.AddSeparator(showCard);
            RelaySwitch macPreviews = new RelaySwitch();
            UiLayout.AddRow(showCard, UiLayout.ActionRow("Message previews", "Include message text. Previews may appear in Windows notification history.", macPreviews, fonts));
            UiLayout.AddSeparator(showCard);
            RelaySwitch macReactions = new RelaySwitch();
            UiLayout.AddRow(showCard, UiLayout.ActionRow("Reactions and similar events", "May include reactions. These alerts use a generic label.", macReactions, fonts));
            UiLayout.AddSeparator(showCard);
            Label sharedStatus = UiLayout.MakeText(GetSharedSettingsStatusText(), UiRole.Muted, fonts.Secondary, new Padding(0, 0, 0, UiSpace.S12));
            sharedStatus.AccessibleName = "Mac settings sharing status";
            _sharedStatusLabel = sharedStatus;
            UiLayout.AddRow(showCard, sharedStatus);

            CardPanel quietCard = UiLayout.NewCard("When to stay quiet", "Skipped messages are never sent to this PC.", fonts);
            RelaySwitch macSkipRead = new RelaySwitch();
            UiLayout.AddRow(quietCard, UiLayout.ActionRow("Skip messages I've already read", "Checked just before sending, so it mostly catches messages that waited while this PC was unreachable. A conversation left open in Messages on the Mac counts as read.", macSkipRead, fonts));
            UiLayout.AddSeparator(quietCard);
            RelaySwitch macQuietActive = new RelaySwitch();
            UiLayout.AddRow(quietCard, UiLayout.ActionRow("Stay quiet while I'm active in a chat", "No alert for a conversation you sent or read a message in recently, on any of your devices.", macQuietActive, fonts));
            TextBox macActiveMinutes = new TextBox { MaxLength = 2, TextAlign = HorizontalAlignment.Center, AccessibleName = "Minutes to stay quiet after activity in a conversation" };
            FieldHost macActiveMinutesHost;
            UiLayout.AddRow(quietCard, MinutesRow("For", macActiveMinutes, "minutes after you were active", fonts, out macActiveMinutesHost));
            UiLayout.AddSeparator(quietCard);
            RelaySwitch macSkipOld = new RelaySwitch();
            UiLayout.AddRow(quietCard, UiLayout.ActionRow("Ignore old or iCloud-synced messages", "Older or unreadable timestamps are skipped. Turn this off only to catch up on the full backlog.", macSkipOld, fonts));
            TextBox macMaximumAge = new TextBox { MaxLength = 4, TextAlign = HorizontalAlignment.Center, AccessibleName = "Maximum message age in minutes" };
            FieldHost macMaximumAgeHost;
            UiLayout.AddRow(quietCard, MinutesRow("Older than", macMaximumAge, "minutes", fonts, out macMaximumAgeHost));

            Control[] sharedControls = { macNames, macPreviews, macReactions, macSkipRead, macQuietActive, macActiveMinutes, macSkipOld, macMaximumAge };
            RelaySwitch[] sharedSwitches = { macNames, macPreviews, macReactions, macSkipRead, macQuietActive, macSkipOld };
            Action<SharedSettings> showShared = delegate(SharedSettings values)
            {
                applyingShared = true;
                macNames.Checked = values.IncludeSenderNames;
                macPreviews.Checked = values.IncludeMessagePreviews;
                macReactions.Checked = values.NotifyForReactions;
                macSkipRead.Checked = values.SkipReadMessages;
                macQuietActive.Checked = values.QuietWhileActive;
                macActiveMinutes.Text = values.ActiveMinutes.ToString(CultureInfo.InvariantCulture);
                macSkipOld.Checked = values.SuppressOldMessages;
                macMaximumAge.Text = values.MaximumMessageAgeMinutes.ToString(CultureInfo.InvariantCulture);
                bool available = CurrentSharedSettings() != null;
                foreach (RelaySwitch toggle in sharedSwitches) toggle.Enabled = available;
                macActiveMinutesHost.Dimmed = !(available && values.QuietWhileActive);
                macMaximumAgeHost.Dimmed = !(available && values.SuppressOldMessages);
                applyingShared = false;
            };
            showShared(sharedAtOpen);
            macQuietActive.CheckedChanged += delegate { macActiveMinutesHost.Dimmed = !(macQuietActive.Enabled && macQuietActive.Checked); };
            macSkipOld.CheckedChanged += delegate { macMaximumAgeHost.Dimmed = !(macSkipOld.Enabled && macSkipOld.Checked); };

            // ── Footer: live receiver status and the persistent Save action ──
            DotLabel status = new DotLabel { Name = "StatusText", Text = _listenerStatus, AccessibleName = "Receiver status" };
            status.Tone = StatusToneClassifier.Classify(_listenerStatus);
            _statusLabel = status;
            Label unsaved = UiLayout.MakeText("Unsaved changes", UiRole.Muted, fonts.Secondary, Padding.Empty);
            unsaved.Visible = false;
            RelayButton save = new RelayButton("Save settings", ButtonKind.Primary) { Glyph = ButtonGlyph.Check, AccessibleName = "Save notification and advanced settings" };
            Action<FieldHost, TextBox, string> rejectField = delegate(FieldHost host, TextBox box, string message)
            {
                host.SetError(true);
                UiToast.Show(form, message, StatusTone.Warning);
                box.Focus();
            };
            save.Click += delegate
            {
                TimeSpan validatedStart;
                TimeSpan validatedEnd;
                if (!QuietHoursText.TryParse(quietStart.Text, out validatedStart))
                {
                    rejectField(quietStartHost, quietStart, "Enter quiet hours as times such as 10:00 PM and 7:00 AM.");
                    return;
                }
                if (!QuietHoursText.TryParse(quietEnd.Text, out validatedEnd))
                {
                    rejectField(quietEndHost, quietEnd, "Enter quiet hours as times such as 10:00 PM and 7:00 AM.");
                    return;
                }
                string validatedTarget;
                if (!TryNormalizeRdpTarget(rdpTarget.Text, out validatedTarget))
                {
                    pages.SelectedIndex = 0;
                    setAdvancedExpanded(true);
                    rejectField(rdpTargetHost, rdpTarget, "Enter an IP address or host name, optionally followed by :port, such as mac-vm.local:3390.");
                    return;
                }
                if (!NetworkAddresses.IsUsableListenAddress(listenAddress.Text))
                {
                    pages.SelectedIndex = 0;
                    setAdvancedExpanded(true);
                    rejectField(listenAddressHost, listenAddress, "Leave the listen address blank, or enter one of this PC's IPv4 addresses: " + String.Join(", ", NetworkAddresses.LocalIPv4().ToArray()) + ".");
                    return;
                }
                int activeMinutes;
                int maximumAge;
                bool sharedAvailable = CurrentSharedSettings() != null;
                if (sharedAvailable && (!Int32.TryParse(macActiveMinutes.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out activeMinutes) || activeMinutes < 1 || activeMinutes > 60))
                {
                    pages.SelectedIndex = 1;
                    rejectField(macActiveMinutesHost, macActiveMinutes, "Enter how long to stay quiet as 1 to 60 minutes.");
                    return;
                }
                if (sharedAvailable && (!Int32.TryParse(macMaximumAge.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out maximumAge) || maximumAge < 1 || maximumAge > 1440))
                {
                    pages.SelectedIndex = 1;
                    rejectField(macMaximumAgeHost, macMaximumAge, "Enter the maximum message age as 1 to 1440 minutes.");
                    return;
                }
                try
                {
                    if (sharedAvailable)
                    {
                        SaveSharedSettingsFromUi(new SharedSettings
                        {
                            IncludeSenderNames = macNames.Checked,
                            IncludeMessagePreviews = macPreviews.Checked,
                            NotifyForReactions = macReactions.Checked,
                            SkipReadMessages = macSkipRead.Checked,
                            QuietWhileActive = macQuietActive.Checked,
                            ActiveMinutes = Int32.Parse(macActiveMinutes.Text.Trim(), CultureInfo.InvariantCulture),
                            SuppressOldMessages = macSkipOld.Checked,
                            MaximumMessageAgeMinutes = Int32.Parse(macMaximumAge.Text.Trim(), CultureInfo.InvariantCulture)
                        });
                        showShared(CurrentSharedSettings());
                    }
                    bool listenChanged = SaveSettings(quietHours.Checked, validatedStart, validatedEnd, mutedSenders.Text, validatedTarget, allowPairedMacOnly.Checked, _lastMacAddress,
                        macQuietAlert.Checked, clickOpensMac.Checked, listenAddress.Text, discoverable.Checked);
                    quietStart.Text = QuietHoursText.Format(validatedStart);
                    quietEnd.Text = QuietHoursText.Format(validatedEnd);
                    listenAddress.Text = _listenAddress;
                    unsaved.Visible = false;
                    if (listenChanged) RestartListeners();
                    UiToast.Show(form, "Settings saved.", StatusTone.Success);
                }
                catch (Exception ex)
                {
                    UiToast.Show(form, "Couldn't save settings: " + ex.Message, StatusTone.Destructive);
                }
            };
            Panel footer = UiLayout.Footer(status, unsaved, save);
            // Long status text wraps within the footer instead of being cut off.
            status.Dock = DockStyle.Fill;
            // Save sits a little apart from the "Unsaved changes" note it clears.
            save.Margin = new Padding(UiSpace.S16, 0, 0, 0);

            EventHandler markUnsaved = delegate { if (!applyingShared) unsaved.Visible = true; };
            foreach (Control control in sharedControls)
            {
                RelaySwitch toggle = control as RelaySwitch;
                if (toggle != null) toggle.CheckedChanged += markUnsaved;
                else control.TextChanged += markUnsaved;
            }
            // The Mac changed its settings while this window is open: show them unless there are unsaved edits here.
            _sharedSettingsChangedByMac = delegate(SharedSettings values)
            {
                if (form.IsDisposed) return;
                if (unsaved.Visible)
                {
                    QueueStatus("The Mac changed its notification settings. Saving here will replace them with what's shown.");
                    return;
                }
                showShared(values);
            };
            quietHours.CheckedChanged += markUnsaved;
            quietStart.TextChanged += markUnsaved;
            quietEnd.TextChanged += markUnsaved;
            mutedSenders.TextChanged += markUnsaved;
            rdpTarget.TextChanged += markUnsaved;
            allowPairedMacOnly.CheckedChanged += markUnsaved;
            macQuietAlert.CheckedChanged += markUnsaved;
            clickOpensMac.CheckedChanged += markUnsaved;
            listenAddress.TextChanged += markUnsaved;
            discoverable.CheckedChanged += markUnsaved;

            // ── Scrolling body: tracks the window width; two columns when there is room ──
            SlimScrollPanel scroll = NewPageScroll();
            TableLayoutPanel page = NewPageStack(scroll);
            bool? wideLayout = null;
            Action updatePageLayout = delegate
            {
                bool wide = scroll.ClientSize.Width >= UiPaint.Px(940);
                if (wideLayout.HasValue && wideLayout.Value == wide) return;
                wideLayout = wide;
                page.SuspendLayout();
                page.Controls.Clear();
                page.ColumnStyles.Clear();
                page.RowStyles.Clear();
                if (wide)
                {
                    // Pairing gets the wider column so the 64-character fingerprint stays fully visible.
                    page.ColumnCount = 2;
                    page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
                    page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
                    page.RowCount = 2;
                    page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    pairingCard.Margin = new Padding(0, 0, UiSpace.S8, UiSpace.S16);
                    notifyCard.Margin = new Padding(UiSpace.S8, 0, 0, UiSpace.S16);
                    page.Controls.Add(pairingCard, 0, 0);
                    page.Controls.Add(notifyCard, 1, 0);
                    page.Controls.Add(advancedCard, 0, 1);
                    page.SetColumnSpan(advancedCard, 2);
                }
                else
                {
                    page.ColumnCount = 1;
                    page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                    page.RowCount = 0;
                    pairingCard.Margin = new Padding(0, 0, 0, UiSpace.S16);
                    notifyCard.Margin = new Padding(0, 0, 0, UiSpace.S16);
                    UiLayout.AddRow(page, pairingCard);
                    UiLayout.AddRow(page, notifyCard);
                    UiLayout.AddRow(page, advancedCard);
                    page.SetColumnSpan(advancedCard, 1);
                }
                page.ResumeLayout(true);
            };
            updatePageLayout();
            scroll.Resize += delegate { updatePageLayout(); };

            SlimScrollPanel macScroll = NewPageScroll();
            macScroll.Visible = false;
            TableLayoutPanel macPage = NewPageStack(macScroll);
            bool? macWideLayout = null;
            Action updateMacLayout = delegate
            {
                bool wide = macScroll.ClientSize.Width >= UiPaint.Px(940);
                if (macWideLayout.HasValue && macWideLayout.Value == wide) return;
                macWideLayout = wide;
                macPage.SuspendLayout();
                macPage.Controls.Clear();
                macPage.ColumnStyles.Clear();
                macPage.RowStyles.Clear();
                if (wide)
                {
                    macPage.ColumnCount = 2;
                    macPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                    macPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                    macPage.RowCount = 1;
                    macPage.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    showCard.Margin = new Padding(0, 0, UiSpace.S8, UiSpace.S16);
                    quietCard.Margin = new Padding(UiSpace.S8, 0, 0, UiSpace.S16);
                    macPage.Controls.Add(showCard, 0, 0);
                    macPage.Controls.Add(quietCard, 1, 0);
                }
                else
                {
                    macPage.ColumnCount = 1;
                    macPage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                    macPage.RowCount = 0;
                    showCard.Margin = new Padding(0, 0, 0, UiSpace.S16);
                    quietCard.Margin = new Padding(0, 0, 0, UiSpace.S16);
                    UiLayout.AddRow(macPage, showCard);
                    UiLayout.AddRow(macPage, quietCard);
                }
                macPage.ResumeLayout(true);
            };
            // Lay the Mac page out now, so its cards are in the window when the theme is applied below.
            updateMacLayout();
            macScroll.Resize += delegate { updateMacLayout(); };
            pages.SelectedIndexChanged += delegate
            {
                bool showMac = pages.SelectedIndex == 1;
                form.SuspendLayout();
                macScroll.Visible = showMac;
                scroll.Visible = !showMac;
                form.ResumeLayout(true);
                if (showMac) updateMacLayout();
                else updatePageLayout();
            };

            form.Controls.Add(macScroll);
            form.Controls.Add(scroll);
            form.Controls.Add(header);
            form.Controls.Add(footer);

            UiLayout.ApplyTheme(form, RelayPalette.Current());
            form.HandleCreated += delegate { NativeTheme.Apply(form, RelayPalette.Current()); };
            form.Shown += delegate
            {
                NativeTheme.Apply(form, RelayPalette.Current());
                // Don't open with the read-only address list fully selected.
                ips.Select(0, 0);
            };
            UiLayout.FollowSystemTheme(form, delegate(RelayPalette palette) { UiLayout.ApplyTheme(form, palette); });
            form.FormClosed += delegate
            {
                _sharedSettingsChangedByMac = null;
                _sharedStatusLabel = null;
                copyResetTimer.Stop();
                copyResetTimer.Dispose();
                fingerprintResetTimer.Stop();
                fingerprintResetTimer.Dispose();
                clearTokenTimer.Stop();
                clearTokenTimer.Dispose();
            };
            // The controls use these fonts until the form and its controls are disposed.
            form.Disposed += delegate { fonts.Dispose(); };
            return form;
        }

        /// <summary>
        /// Feedback that isn't tied to a Settings control: a toast when Settings is open, otherwise a
        /// styled notice (for example after "Open Mac Remote Desktop" from the tray menu).
        /// </summary>
        private void ShowFeedback(string title, string message, StatusTone tone)
        {
            if (_settings != null && !_settings.IsDisposed && _settings.Visible && _settings.WindowState != FormWindowState.Minimized)
                UiToast.Show(_settings, message, tone);
            else
                RelayDialog.Inform(null, title, message);
        }

        /// <summary>A page-colored area with the slim scroll bar that keeps its content to the spec's 1320 px maximum width, centered.</summary>
        private static SlimScrollPanel NewPageScroll()
        {
            return new SlimScrollPanel { Dock = DockStyle.Fill, MaxContentWidth = 1320 };
        }

        private static TableLayoutPanel NewPageStack(SlimScrollPanel scroll)
        {
            TableLayoutPanel page = UiLayout.NewStack();
            page.Padding = new Padding(UiSpace.S24, UiSpace.S16, UiSpace.S24, 0);
            scroll.Content = page;
            return page;
        }

        /// <summary>A "label [number] unit" row, indented under the switch it belongs to.</summary>
        private static TableLayoutPanel MinutesRow(string label, TextBox input, string unit, UiFonts fonts, out FieldHost host)
        {
            TableLayoutPanel row = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, UiSpace.S12), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
            for (int column = 0; column < 3; column++) row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label before = UiLayout.MakeText(label, UiRole.Muted, fonts.Body, new Padding(0, 0, UiSpace.S8, 0));
            Label after = UiLayout.MakeText(unit, UiRole.Muted, fonts.Body, new Padding(UiSpace.S8, 0, 0, 0));
            before.Anchor = AnchorStyles.Left;
            after.Anchor = AnchorStyles.Left;
            host = new FieldHost(input, 1) { PreferredWidth = 64, Anchor = AnchorStyles.Left };
            row.Controls.Add(before, 0, 0);
            row.Controls.Add(host, 1, 0);
            row.Controls.Add(after, 2, 0);
            return row;
        }
    }
}
