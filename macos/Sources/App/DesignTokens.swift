import AppKit
import SwiftUI

// MARK: - Bubblecast design tokens (Mac)
//
// One place for every color, spacing step, control height, radius and text size in the Mac app.
// Bubblecast for Windows uses the same values in windows/shared/BubblecastUi.cs; keep them in step.

/// Color tokens. Depth comes from surface steps (page → chrome → panel → panelRaised → panelSoft)
/// with hairline borders, plus one teal accent for focus, selection and the primary action.
/// Every color resolves against the current appearance, so the window follows light/dark without a restart.
enum RelayTheme {
    // Values from the DESIGN.md section 4 token table.
    static let page = dynamic(light: 0xF3F3F6, dark: 0x111113)
    static let chrome = dynamic(light: 0xEBEBF0, dark: 0x171719)
    static let panel = dynamic(light: 0xFFFFFF, dark: 0x1A1A1D)
    /// Rows, tiles and hover fills.
    static let panelRaised = dynamic(light: 0xF2F2F5, dark: 0x252529)
    /// Pressed or selected fills.
    static let panelSoft = dynamic(light: 0xE5E5EB, dark: 0x2E2E33)
    /// Inputs and selects.
    static let field = dynamic(light: 0xFFFFFF, dark: 0x141416)
    /// Hairlines between cards and rows.
    static let border = dynamic(light: 0xDADAE1, dark: 0x333338)
    /// Control outlines: at least 3:1 against the panel in both themes.
    static let controlBorder = dynamic(light: 0x84848F, dark: 0x72727A)
    static let foreground = dynamic(light: 0x17171B, dark: 0xF5F5F6)
    static let mutedForeground = dynamic(light: 0x595965, dark: 0xB0B0B9)
    static let accent = dynamic(light: 0x0B7487, dark: 0x55C9DC)
    /// Text and glyphs drawn on an accent fill.
    static let accentInk = dynamic(light: 0xFFFFFF, dark: 0x071B21)
    static let accentSoft = dynamic(light: 0xDCF1F5, dark: 0x173B46)
    static let success = dynamic(light: 0x1D7340, dark: 0x91D8AD)
    static let warning = dynamic(light: 0x8A5A00, dark: 0xF5CA76)
    static let destructive = dynamic(light: 0xB3261E, dark: 0xFFA5AC)

    private static func dynamic(light: UInt32, dark: UInt32) -> Color {
        let lightColor = rgb(light)
        let darkColor = rgb(dark)
        return Color(nsColor: NSColor(name: nil) { appearance in
            appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? darkColor : lightColor
        })
    }

    private static func rgb(_ hex: UInt32) -> NSColor {
        NSColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255,
                green: CGFloat((hex >> 8) & 0xFF) / 255,
                blue: CGFloat(hex & 0xFF) / 255,
                alpha: 1)
    }
}

/// Spacing scale: 4, 8, 12, 16, 20, 24, 32. Nothing in between.
enum Space {
    static let s4: CGFloat = 4
    static let s8: CGFloat = 8
    static let s12: CGFloat = 12
    static let s16: CGFloat = 16
    static let s20: CGFloat = 20
    static let s24: CGFloat = 24
    static let s32: CGFloat = 32
}

/// Control heights: standard for page actions and text fields, compact inside settings rows.
enum ControlHeight {
    static let standard: CGFloat = 34
    static let compact: CGFloat = 28
}

enum Radius {
    static let control: CGFloat = 6
    static let card: CGFloat = 8
    static let sheet: CGFloat = 10
    static let pill: CGFloat = 999
}

/// Type scale: body 14, secondary 12, 11 only for minor metadata, section headings 16 semibold.
enum TypeScale {
    static let body = Font.system(size: 14)
    static let bodyStrong = Font.system(size: 14, weight: .medium)
    static let secondary = Font.system(size: 12)
    static let secondaryStrong = Font.system(size: 12, weight: .medium)
    static let minimum = Font.system(size: 11)
    static let section = Font.system(size: 16, weight: .semibold)
    static let mono = Font.system(size: 12, design: .monospaced)
}

/// The System / Light / Dark choice in Advanced. Display only.
enum AppearanceChoice: String, CaseIterable, Identifiable {
    case system, light, dark

    var id: String { rawValue }

    var label: String {
        switch self {
        case .system: return "System"
        case .light: return "Light"
        case .dark: return "Dark"
        }
    }

    var colorScheme: ColorScheme? {
        switch self {
        case .system: return nil
        case .light: return .light
        case .dark: return .dark
        }
    }
}
