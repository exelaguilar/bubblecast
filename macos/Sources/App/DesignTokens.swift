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
    static let page = dynamic(light: 0xF3F5F7, dark: 0x0F1215)
    static let chrome = dynamic(light: 0xE9EDF1, dark: 0x15191D)
    static let panel = dynamic(light: 0xFFFFFF, dark: 0x1A1F24)
    static let panelRaised = dynamic(light: 0xFFFFFF, dark: 0x222830)
    static let panelSoft = dynamic(light: 0xEEF2F5, dark: 0x262D35)
    /// Hairlines between cards and rows.
    static let border = dynamic(light: 0xDCE2E7, dark: 0x2B333B)
    /// Control outlines: at least 3:1 against the panel in both themes.
    static let controlBorder = dynamic(light: 0x7E8993, dark: 0x6A7680)
    static let foreground = dynamic(light: 0x111820, dark: 0xE6EBEF)
    /// Secondary text: at least 4.5:1 on panel and panelSoft in both themes.
    static let mutedForeground = dynamic(light: 0x56636E, dark: 0x9AA5AF)
    static let accent = dynamic(light: 0x0B7487, dark: 0x55C9DC)
    /// Text and glyphs drawn on an accent fill.
    static let accentInk = dynamic(light: 0xFFFFFF, dark: 0x062A31)
    static let accentSoft = dynamic(light: 0xE3F0F2, dark: 0x1E3B42)
    static let success = dynamic(light: 0x15803D, dark: 0x4ADE80)
    static let warning = dynamic(light: 0xB45309, dark: 0xFBBF24)
    static let destructive = dynamic(light: 0xB91C1C, dark: 0xF87171)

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
