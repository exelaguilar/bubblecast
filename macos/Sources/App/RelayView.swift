import AppKit
import SwiftUI

// Colors, spacing, control heights, radii and type sizes come from DesignTokens.swift.

private extension RelayStatusLevel {
    var tint: Color {
        switch self {
        case .ok: return RelayTheme.success
        case .info: return RelayTheme.mutedForeground
        case .warning: return RelayTheme.warning
        case .error: return RelayTheme.destructive
        }
    }

    var isProblem: Bool {
        switch self {
        case .warning, .error: return true
        case .ok, .info: return false
        }
    }
}

// MARK: - Settings view

struct RelayView: View {
    @ObservedObject var model: RelayModel
    @State private var advancedExpanded = false
    @FocusState private var focusedField: Field?
    @AppStorage("appearance") private var appearanceRaw = AppearanceChoice.system.rawValue

    private enum Field: Hashable {
        case address, token, fingerprint, overrides
    }

    private var appearance: AppearanceChoice {
        AppearanceChoice(rawValue: appearanceRaw) ?? .system
    }

    var body: some View {
        VStack(spacing: 0) {
            header
            Hairline()
            ScrollView {
                VStack(alignment: .leading, spacing: Space.s16) {
                    statusCard
                    pairingCard
                    alertContentCard
                    quietCard
                    advancedCard
                }
                .padding(Space.s16)
            }
            Hairline()
            footer
        }
        .frame(width: 520, height: windowHeight)
        .background(RelayTheme.page)
        .foregroundStyle(RelayTheme.foreground)
        .font(TypeScale.body)
        .tint(RelayTheme.accent)
        .preferredColorScheme(appearance.colorScheme)
    }

    /// Tall enough to show most settings without scrolling, but never taller than the screen.
    private var windowHeight: CGFloat {
        let available = (NSScreen.main?.visibleFrame.height ?? 800) - Space.s32
        return max(480, min(760, available))
    }

    // MARK: Header and footer

    private var header: some View {
        HStack(spacing: Space.s12) {
            // The Bubblecast app icon (macos/Resources/AppIcon-1024.png). Its artwork includes
            // Apple's icon-grid margin, so the frame is a little larger than the visible 32 px tile.
            Image(nsImage: NSApp.applicationIconImage)
                .resizable()
                .interpolation(.high)
                .frame(width: 40, height: 40)
                .padding(-Space.s4)
                .accessibilityHidden(true)

            VStack(alignment: .leading, spacing: 0) {
                Text("Bubblecast")
                    .font(TypeScale.section)
                Text("Mac → Windows notifications")
                    .font(TypeScale.secondary)
                    .foregroundStyle(RelayTheme.mutedForeground)
            }

            Spacer(minLength: Space.s8)

            StatusBadge(text: connectionBadgeText, level: model.windowsHealthLevel)
                .accessibilityLabel("Windows connection: \(connectionBadgeText)")
        }
        .padding(.horizontal, Space.s16)
        .padding(.vertical, Space.s16)
        .background(RelayTheme.chrome)
    }

    private var footer: some View {
        HStack(spacing: Space.s8) {
            Button("Quit") { NSApp.terminate(nil) }
                .keyboardShortcut("q")
                .buttonStyle(RelayButtonStyle(kind: .destructive, size: .standard))
                .help("Quit Bubblecast. Alerts stop until it runs again.")

            Spacer(minLength: Space.s4)

            if model.hasUnsavedChanges {
                HStack(spacing: Space.s8) {
                    Image(systemName: "pencil.circle.fill")
                        .foregroundStyle(RelayTheme.warning)
                        .accessibilityHidden(true)
                    Text("Unsaved changes")
                        .font(TypeScale.secondary)
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .lineLimit(1)
                }
                .accessibilityElement(children: .combine)
            }

            Button("Send test") { model.sendTest() }
                .buttonStyle(RelayButtonStyle(kind: .secondary, size: .standard))
                .help("Saves settings, then asks Windows to show a test notification")

            Button { model.saveSettings() } label: {
                Label("Save", systemImage: "checkmark")
                    .labelStyle(.titleAndIcon)
            }
                .keyboardShortcut(.defaultAction)
                .buttonStyle(RelayButtonStyle(kind: .primary, size: .standard))
                .accessibilityLabel("Save settings")
        }
        .padding(.horizontal, Space.s16)
        .padding(.vertical, Space.s12)
        .frame(maxWidth: .infinity)
        .background(RelayTheme.chrome)
    }

    // MARK: Sections

    private var statusCard: some View {
        SectionCard("Status", systemImage: "waveform.path.ecg") {
            VStack(alignment: .leading, spacing: Space.s8) {
                StatusCallout(title: "Windows",
                              message: model.windowsHealth,
                              level: model.windowsHealthLevel,
                              symbol: healthSymbol)
                    .accessibilityLabel("Windows health: \(model.windowsHealth)")
                StatusCallout(title: "Relay",
                              message: model.status,
                              level: model.statusLevel,
                              symbol: statusSymbol)
                    .accessibilityLabel("Relay status: \(model.status)")
                HStack {
                    Text("Last successful alert")
                        .foregroundStyle(RelayTheme.mutedForeground)
                    Spacer()
                    Text(model.lastSuccessfulNotification.map { $0.formatted(date: .abbreviated, time: .shortened) } ?? "Never")
                        .monospacedDigit()
                }
                .font(TypeScale.secondary)
                .padding(.top, Space.s4)
                .accessibilityElement(children: .combine)
            }
        }
    }

    private var pairingCard: some View {
        SectionCard("Pairing",
                    subtitle: "Copy these values from Settings on the Windows PC. Requests are signed; attachments are never sent.",
                    systemImage: "network") {
            VStack(alignment: .leading, spacing: Space.s16) {
                FormField(label: "Windows PC address",
                          help: addressHelp,
                          error: addressErrorText) {
                    TextField("e.g. windows-pc.local or 192.168.1.20", text: $model.windowsAddress)
                        .focused($focusedField, equals: .address)
                        .modifier(InputChrome(isFocused: focusedField == .address, isInvalid: addressErrorText != nil))
                        .accessibilityLabel("Windows PC address")
                }

                if !model.discoveredPCs.isEmpty {
                    discoveredPCsList
                }

                FormField(label: "Pairing token",
                          help: "64-character token shown on Windows. Stored in the Mac Keychain.") {
                    SecureField("Paste the pairing token", text: $model.pairingToken)
                        .focused($focusedField, equals: .token)
                        .modifier(InputChrome(isFocused: focusedField == .token))
                        .accessibilityLabel("Pairing token")
                }

                Hairline()

                SwitchRow(title: "Encrypted connection (TLS)",
                          detail: "Encrypts alerts on TCP port 8766 and pins the Windows certificate. HTTP on port 8765 remains available when this is off.",
                          isOn: $model.useTLS)

                FormField(label: "Windows certificate fingerprint (SHA-256)",
                          help: "Leave it blank and click Save to learn it from Windows, then check it matches the fingerprint Windows shows. You can also paste it.") {
                    TextField("64 hexadecimal characters", text: $model.tlsCertificateFingerprint)
                        .focused($focusedField, equals: .fingerprint)
                        .modifier(InputChrome(isFocused: focusedField == .fingerprint, isDisabled: !model.useTLS, monospaced: true))
                        .disabled(!model.useTLS)
                        .accessibilityLabel("Windows TLS SHA-256 certificate fingerprint")
                }
                .opacity(model.useTLS ? 1 : 0.6)
            }
        }
    }

    // The same two groups as the Mac page in Bubblecast for Windows, which edits these settings too.
    private var alertContentCard: some View {
        SectionCard("What alerts show", subtitle: "Chosen here before anything is sent. You can also change these in Bubblecast on Windows.", systemImage: "bell.badge") {
            VStack(alignment: .leading, spacing: Space.s12) {
                SwitchRow(title: "Sender contact name",
                          detail: "Look up the sender in Contacts.",
                          isOn: $model.includeSenderNames)
                Hairline()
                SwitchRow(title: "Message previews",
                          detail: "Off by default. Sends message text to the PC, where it may appear in Windows notification history.",
                          isOn: $model.includeMessagePreviews)
                Hairline()
                SwitchRow(title: "Reactions and similar events",
                          detail: "May include reactions. Apple doesn't document these events; their alerts use a generic label.",
                          isOn: $model.notifyForReactions)
                Hairline()
                Label {
                    Text(model.sharingStatus)
                } icon: {
                    Image(systemName: "arrow.triangle.2.circlepath")
                }
                .font(TypeScale.secondary)
                .foregroundStyle(RelayTheme.mutedForeground)
                .accessibilityLabel("Settings sharing: \(model.sharingStatus)")
            }
        }
    }

    private var quietCard: some View {
        SectionCard("When to stay quiet", subtitle: "Skipped messages are never sent to Windows.", systemImage: "moon") {
            VStack(alignment: .leading, spacing: Space.s12) {
                SwitchRow(title: "Skip messages I've already read",
                          detail: "Checked just before sending, so it mostly catches messages that waited while Windows was unreachable. A conversation left open in Messages on this Mac counts as read.",
                          isOn: $model.skipReadMessages)
                Hairline()
                SwitchRow(title: "Stay quiet while I'm active in a chat",
                          detail: "No alert for a conversation you sent or read a message in recently, on any of your devices.",
                          isOn: $model.quietWhileActive)
                minutesRow(label: "Quiet for", value: $model.activeMinutes, range: SharedSettings.activeMinutesRange,
                           accessibility: "Stay quiet for \(model.activeMinutes) minutes after activity")
                    .disabled(!model.quietWhileActive)
                    .opacity(model.quietWhileActive ? 1 : 0.55)
                Hairline()
                SwitchRow(title: "Ignore old or iCloud-synced messages",
                          detail: "Older or unreadable timestamps are skipped. Turn this off only to catch up on the full backlog.",
                          isOn: $model.suppressOldMessages)
                minutesRow(label: "Maximum message age", value: $model.maximumMessageAgeMinutes, range: SharedSettings.ageRange,
                           accessibility: "Maximum message age: \(model.maximumMessageAgeMinutes) minutes")
                    .disabled(!model.suppressOldMessages)
                    .opacity(model.suppressOldMessages ? 1 : 0.55)
            }
        }
    }

    /// A compact "label … N min [stepper]" row on a soft background, one standard control tall.
    private func minutesRow(label: String, value: Binding<Int>, range: ClosedRange<Int>, accessibility: String) -> some View {
        HStack(spacing: Space.s8) {
            Text(label)
                .font(TypeScale.secondary)
                .foregroundStyle(RelayTheme.mutedForeground)
            Spacer()
            Text("\(value.wrappedValue) min")
                .font(TypeScale.secondaryStrong)
                .monospacedDigit()
            Stepper(accessibility, value: value, in: range)
                .labelsHidden()
                .controlSize(.small)
        }
        .padding(.horizontal, Space.s12)
        .frame(minHeight: ControlHeight.standard)
        .background(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).fill(RelayTheme.panelRaised))
    }

    private var advancedCard: some View {
        VStack(alignment: .leading, spacing: 0) {
            Button {
                withAnimation(.easeOut(duration: 0.15)) { advancedExpanded.toggle() }
            } label: {
                HStack(spacing: Space.s8) {
                    Image(systemName: "slider.horizontal.3")
                        .font(TypeScale.secondaryStrong)
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .frame(width: 16)
                    VStack(alignment: .leading, spacing: 0) {
                        Text("Advanced")
                            .font(TypeScale.bodyStrong)
                        Text("Appearance, name overrides, login item, and diagnostics")
                            .font(TypeScale.secondary)
                            .foregroundStyle(RelayTheme.mutedForeground)
                    }
                    Spacer()
                    Image(systemName: "chevron.right")
                        .font(TypeScale.secondaryStrong)
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .rotationEffect(.degrees(advancedExpanded ? 90 : 0))
                }
                .padding(Space.s16)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Advanced")
            .accessibilityValue(advancedExpanded ? "Expanded" : "Collapsed")

            if advancedExpanded {
                Hairline()
                VStack(alignment: .leading, spacing: Space.s16) {
                    HStack(spacing: Space.s12) {
                        VStack(alignment: .leading, spacing: Space.s4) {
                            Text("Appearance")
                                .font(TypeScale.bodyStrong)
                            Text("Follow macOS, or always use light or dark.")
                                .font(TypeScale.secondary)
                                .foregroundStyle(RelayTheme.mutedForeground)
                        }
                        Spacer(minLength: Space.s8)
                        Picker("Appearance", selection: $appearanceRaw) {
                            ForEach(AppearanceChoice.allCases) { choice in
                                Text(choice.label).tag(choice.rawValue)
                            }
                        }
                        .pickerStyle(.segmented)
                        .labelsHidden()
                        .fixedSize()
                    }

                    Hairline()

                    FormField(label: "Sender name overrides",
                              help: "One per line: address = name. Used before Contacts.") {
                        TextEditor(text: $model.senderNameOverrides)
                            .font(TypeScale.mono)
                            .scrollContentBackground(.hidden)
                            .focused($focusedField, equals: .overrides)
                            .frame(height: 80)
                            .modifier(InputChrome(isFocused: focusedField == .overrides, monospaced: true, multiline: true))
                            .accessibilityLabel("Sender name overrides")
                    }

                    Hairline()

                    SwitchRow(title: "Open at login",
                              detail: model.loginItemStatus,
                              isOn: Binding(
                                get: { model.openAtLogin },
                                set: { model.setOpenAtLogin($0) }
                              ))
                    if model.loginItemStatus.contains("Approval needed") {
                        Button("Open Login Items settings") { model.openLoginItemsSettings() }
                            .buttonStyle(RelayButtonStyle(kind: .secondary, size: .compact))
                    }
                    Text("A headless VM also needs automatic login, or a manual login after reboot, because Messages and privacy permissions belong to the user session.")
                        .font(TypeScale.secondary)
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .fixedSize(horizontal: false, vertical: true)

                    Hairline()

                    VStack(alignment: .leading, spacing: Space.s8) {
                        Text("Diagnostics")
                            .font(TypeScale.bodyStrong)
                        Grid(alignment: .leading, horizontalSpacing: Space.s12, verticalSpacing: Space.s4) {
                            diagnosticRow("Suppressed old/undated", "\(model.suppressedOldMessageCount)")
                            diagnosticRow("Duplicates", "\(model.duplicateMessageCount)")
                            diagnosticRow("Skipped as seen", "\(model.skippedSeenCount)")
                            diagnosticRow("Catch-up rows", "\(model.catchUpSummaryCount)")
                            diagnosticRow("Cursor re-baselines", "\(model.cursorRebaselineCount)")
                            diagnosticRow("Timestamp units", model.timestampUnitSummary)
                            diagnosticRow("Contact lookup", model.contactLookupSummary)
                        }
                        // Actions on the right side by side; Reset at the far right.
                        HStack(spacing: Space.s8) {
                            Spacer()
                            Button("Copy privacy-safe diagnostics") { model.copyDiagnostics() }
                                .buttonStyle(RelayButtonStyle(kind: .secondary, size: .compact))
                            Button("Reset counters") { model.resetCounters() }
                                .buttonStyle(RelayButtonStyle(kind: .secondary, size: .compact))
                        }
                        .padding(.top, Space.s4)
                    }
                }
                .padding(Space.s16)
            }
        }
        .cardChrome()
    }

    /// Bubblecast receivers announcing on the local network, each with a one-click "Use".
    private var discoveredPCsList: some View {
        VStack(alignment: .leading, spacing: Space.s8) {
            Text("Found on your network")
                .font(TypeScale.secondaryStrong)
                .foregroundStyle(RelayTheme.mutedForeground)
            ForEach(model.discoveredPCs, id: \.self) { name in
                HStack(spacing: Space.s8) {
                    Image(systemName: "desktopcomputer")
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .accessibilityHidden(true)
                    Text(name)
                        .font(TypeScale.bodyStrong)
                        .lineLimit(1)
                        .truncationMode(.middle)
                        .help(name)
                    Spacer(minLength: Space.s8)
                    if model.windowsAddress == WindowsDiscovery.address(forName: name) {
                        Label("Selected", systemImage: "checkmark")
                            .font(TypeScale.secondaryStrong)
                            .foregroundStyle(RelayTheme.success)
                            .frame(height: ControlHeight.compact)
                    } else {
                        Button("Use") { model.useDiscoveredPC(name) }
                            .buttonStyle(RelayButtonStyle(kind: .secondary, size: .compact))
                            .accessibilityLabel("Use \(name)")
                    }
                }
                .padding(.horizontal, Space.s12)
                .padding(.vertical, Space.s4)
                .background(RoundedRectangle(cornerRadius: Radius.control, style: .continuous).fill(RelayTheme.panelRaised))
            }
        }
    }

    /// Returns the GridRow itself (not a wrapper view) so Grid aligns its columns.
    private func diagnosticRow(_ label: String, _ value: String) -> some View {
        GridRow {
            Text(label)
                .font(TypeScale.secondary)
                .foregroundStyle(RelayTheme.mutedForeground)
                .gridColumnAlignment(.leading)
            Text(value)
                .font(TypeScale.secondary)
                .monospacedDigit()
                .fixedSize(horizontal: false, vertical: true)
                .textSelection(.enabled)
        }
    }

    // MARK: Derived text

    private var connectionBadgeText: String {
        switch model.windowsHealthLevel {
        case .ok: return "Paired"
        case .info: return "Not verified"
        case .warning: return "Needs attention"
        case .error: return "Unreachable"
        }
    }

    /// The model reports an empty address as guidance, not as an error.
    private var addressErrorText: String? {
        guard let addressError = model.addressError, !model.windowsAddress.isEmpty else { return nil }
        return addressError
    }

    private var addressHelp: String {
        if let addressError = model.addressError, model.windowsAddress.isEmpty { return addressError }
        return "Host name, IPv4 address, or bracketed IPv6 address."
    }

    private var statusSymbol: String {
        switch model.statusLevel {
        case .ok: return "checkmark.circle.fill"
        case .info: return "info.circle"
        case .warning: return "exclamationmark.triangle.fill"
        case .error: return "xmark.octagon.fill"
        }
    }

    private var healthSymbol: String {
        switch model.windowsHealthLevel {
        case .ok: return "checkmark.circle.fill"
        case .info: return "network"
        case .warning: return "exclamationmark.triangle.fill"
        case .error: return "xmark.octagon.fill"
        }
    }
}

// MARK: - Components

private struct Hairline: View {
    var body: some View {
        Rectangle()
            .fill(RelayTheme.border)
            .frame(height: 1)
            .accessibilityHidden(true)
    }
}

private struct CardChrome: ViewModifier {
    func body(content: Content) -> some View {
        content
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: Radius.card, style: .continuous)
                    .fill(RelayTheme.panel)
            )
            .overlay(
                RoundedRectangle(cornerRadius: Radius.card, style: .continuous)
                    .strokeBorder(RelayTheme.border, lineWidth: 1)
            )
    }
}

private extension View {
    func cardChrome() -> some View { modifier(CardChrome()) }
}

private struct SectionCard<Content: View>: View {
    let title: String
    let subtitle: String?
    let systemImage: String
    let content: Content

    init(_ title: String, subtitle: String? = nil, systemImage: String, @ViewBuilder content: () -> Content) {
        self.title = title
        self.subtitle = subtitle
        self.systemImage = systemImage
        self.content = content()
    }

    var body: some View {
        VStack(alignment: .leading, spacing: Space.s16) {
            HStack(alignment: .firstTextBaseline, spacing: Space.s8) {
                Image(systemName: systemImage)
                    .font(TypeScale.bodyStrong)
                    .foregroundStyle(RelayTheme.accent)
                    .frame(width: 17)
                    .accessibilityHidden(true)
                VStack(alignment: .leading, spacing: Space.s4) {
                    Text(title)
                        .font(TypeScale.section)
                        .accessibilityAddTraits(.isHeader)
                    if let subtitle {
                        Text(subtitle)
                            .font(TypeScale.secondary)
                            .foregroundStyle(RelayTheme.mutedForeground)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
            content
        }
        .padding(Space.s16)
        .cardChrome()
    }
}

private struct FormField<Content: View>: View {
    let label: String
    let help: String?
    let error: String?
    let content: Content

    init(label: String, help: String? = nil, error: String? = nil, @ViewBuilder content: () -> Content) {
        self.label = label
        self.help = help
        self.error = error
        self.content = content()
    }

    var body: some View {
        VStack(alignment: .leading, spacing: Space.s8) {
            Text(label)
                .font(TypeScale.bodyStrong)
            content
            if let error {
                Label(error, systemImage: "exclamationmark.circle.fill")
                    .font(TypeScale.secondary)
                    .foregroundStyle(RelayTheme.destructive)
                    .fixedSize(horizontal: false, vertical: true)
            } else if let help {
                Text(help)
                    .font(TypeScale.secondary)
                    .foregroundStyle(RelayTheme.mutedForeground)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }
}

/// A 34 px text field frame (taller for a multi-line editor) with a 3:1 outline and an accent focus ring
/// drawn inside its bounds, so nothing around it clips the ring.
private struct InputChrome: ViewModifier {
    var isFocused: Bool
    var isInvalid: Bool = false
    var isDisabled: Bool = false
    var monospaced: Bool = false
    var multiline: Bool = false

    func body(content: Content) -> some View {
        content
            .textFieldStyle(.plain)
            .font(monospaced ? TypeScale.mono : TypeScale.body)
            .padding(.horizontal, Space.s12)
            .padding(.vertical, multiline ? Space.s8 : 0)
            .frame(minHeight: ControlHeight.standard)
            .background(
                RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                    .fill(isDisabled ? RelayTheme.panelRaised : RelayTheme.field)
            )
            .overlay(
                RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                    .strokeBorder(borderColor, lineWidth: isFocused || isInvalid ? 2 : 1)
            )
            .animation(.easeOut(duration: 0.12), value: isFocused)
    }

    private var borderColor: Color {
        if isInvalid { return RelayTheme.destructive }
        return isFocused ? RelayTheme.accent : RelayTheme.controlBorder
    }
}

private struct SwitchRow: View {
    let title: String
    let detail: String?
    @Binding var isOn: Bool

    var body: some View {
        Toggle(isOn: $isOn) {
            VStack(alignment: .leading, spacing: Space.s4) {
                Text(title)
                    .font(TypeScale.bodyStrong)
                    .foregroundStyle(RelayTheme.foreground)
                if let detail {
                    Text(detail)
                        .font(TypeScale.secondary)
                        .foregroundStyle(RelayTheme.mutedForeground)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .toggleStyle(.switch)
        .controlSize(.small)
        .tint(RelayTheme.accent)
    }
}

/// A 28 px pill naming the connection state; the dot repeats the state's color, the text names it.
private struct StatusBadge: View {
    let text: String
    let level: RelayStatusLevel

    var body: some View {
        HStack(spacing: Space.s8) {
            Circle()
                .fill(level.tint)
                .frame(width: 8, height: 8)
            Text(text)
                .font(TypeScale.secondaryStrong)
                .foregroundStyle(level == .info ? RelayTheme.foreground : level.tint)
                .lineLimit(1)
        }
        .padding(.horizontal, Space.s12)
        .frame(height: ControlHeight.compact)
        .background(Capsule().fill(level == .info ? RelayTheme.panelSoft : level.tint.opacity(0.12)))
        .overlay(Capsule().strokeBorder(level == .info ? RelayTheme.border : level.tint.opacity(0.35), lineWidth: 1))
    }
}

private struct StatusCallout: View {
    let title: String
    let message: String
    let level: RelayStatusLevel
    let symbol: String

    var body: some View {
        HStack(alignment: .top, spacing: Space.s12) {
            Image(systemName: symbol)
                .font(TypeScale.bodyStrong)
                .foregroundStyle(level.tint)
                .frame(width: 16)
                .padding(.top, 1)
            VStack(alignment: .leading, spacing: Space.s4) {
                Text(title)
                    .font(TypeScale.secondaryStrong)
                    .foregroundStyle(RelayTheme.mutedForeground)
                Text(message)
                    .font(TypeScale.body)
                    .foregroundStyle(level.isProblem ? level.tint : RelayTheme.foreground)
                    .fixedSize(horizontal: false, vertical: true)
                    .textSelection(.enabled)
            }
            Spacer(minLength: 0)
        }
        .padding(Space.s12)
        .background(
            RoundedRectangle(cornerRadius: Radius.card, style: .continuous)
                .fill(level.isProblem ? level.tint.opacity(0.08) : RelayTheme.panelRaised)
        )
        .overlay(
            RoundedRectangle(cornerRadius: Radius.card, style: .continuous)
                .strokeBorder(level.isProblem ? level.tint.opacity(0.35) : Color.clear, lineWidth: 1)
        )
        .accessibilityElement(children: .combine)
    }
}

/// Buttons at the two control heights: standard (34) for footer actions, compact (28) inside rows.
/// Same-role buttons share a minimum width so a group lines up. There is no ghost style: real actions look like buttons.
private struct RelayButtonStyle: ButtonStyle {
    enum Kind {
        case primary
        case secondary
        /// Red outline and text, for actions that stop or remove something.
        case destructive
    }

    enum Size {
        case standard
        case compact
    }

    let kind: Kind
    var size: Size = .compact

    func makeBody(configuration: Configuration) -> some View {
        RelayButtonBody(configuration: configuration, kind: kind, size: size)
    }
}

private struct RelayButtonBody: View {
    let configuration: ButtonStyleConfiguration
    let kind: RelayButtonStyle.Kind
    let size: RelayButtonStyle.Size
    @Environment(\.isEnabled) private var isEnabled
    @Environment(\.isFocused) private var isFocused
    @State private var isHovering = false

    var body: some View {
        configuration.label
            .font(size == .standard ? TypeScale.bodyStrong : TypeScale.secondaryStrong)
            .lineLimit(1)
            .padding(.horizontal, size == .standard ? Space.s16 : Space.s12)
            .frame(minWidth: size == .standard ? 80 : 64)
            .frame(height: size == .standard ? ControlHeight.standard : ControlHeight.compact)
            .foregroundStyle(foreground)
            .background(
                RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                    .fill(background)
            )
            .overlay(
                RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                    .strokeBorder(border, lineWidth: 1)
            )
            // Keyboard focus (Full Keyboard Access): a 2 px ring inside the button's own bounds.
            .overlay(
                RoundedRectangle(cornerRadius: Radius.control, style: .continuous)
                    .inset(by: kind == .primary ? 2 : 0)
                    .strokeBorder(kind == .primary ? RelayTheme.panel : RelayTheme.accent, lineWidth: isFocused ? 2 : 0)
            )
            .opacity(isEnabled ? (configuration.isPressed ? 0.8 : 1) : 0.5)
            .contentShape(RoundedRectangle(cornerRadius: Radius.control, style: .continuous))
            .onHover { isHovering = $0 }
    }

    private var background: Color {
        switch kind {
        case .primary: return RelayTheme.foreground.opacity(isHovering ? 0.88 : 1)
        case .secondary: return isHovering ? RelayTheme.panelRaised : RelayTheme.panel
        case .destructive: return isHovering ? RelayTheme.destructive.opacity(0.12) : RelayTheme.panel
        }
    }

    private var foreground: Color {
        switch kind {
        case .primary: return RelayTheme.panel
        case .secondary: return RelayTheme.foreground
        case .destructive: return RelayTheme.destructive
        }
    }

    private var border: Color {
        switch kind {
        case .primary: return Color.clear
        case .secondary: return RelayTheme.controlBorder
        case .destructive: return RelayTheme.destructive.opacity(0.7)
        }
    }
}
