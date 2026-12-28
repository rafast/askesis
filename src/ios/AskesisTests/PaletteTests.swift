import Testing
import UIKit

@testable import Askesis

@Test(arguments: [UIUserInterfaceStyle.dark, .light])
func paletteTextMeetsContrast(style: UIUserInterfaceStyle) {
  let background = paletteColor("background", style: style)
  let card = paletteColor("card", style: style)
  let text = paletteColor("text", style: style)
  let secondaryText = paletteColor("secondaryText", style: style)
  let accent = paletteColor("accent", style: style)
  let accentFill = paletteColor("accentFill", style: style)
  let onAccentFill = paletteColor("onAccentFill", style: style)
  let chartBand = paletteColor("chartBand", style: style)

  #expect(contrast(text, background) >= 4.5)
  #expect(contrast(text, card) >= 4.5)
  #expect(contrast(secondaryText, background) >= 4.5)
  #expect(contrast(secondaryText, card) >= 4.5)
  #expect(contrast(accent, background) >= 4.5)
  #expect(contrast(accent, card) >= 4.5)
  #expect(contrast(onAccentFill, accentFill) >= 4.5)
  #expect(contrast(text, chartBand) >= 4.5)
}

private func paletteColor(_ name: String, style: UIUserInterfaceStyle) -> UIColor {
  let traits = UITraitCollection(userInterfaceStyle: style)
  guard let color = UIColor(named: name)?.resolvedColor(with: traits) else {
    Issue.record("The asset catalog has no color named \(name).")
    return .clear
  }
  return color
}

/// Contrast as WCAG defines it: (L1 + 0.05) / (L2 + 0.05), with L1 the lighter
/// relative luminance.
private func contrast(_ first: UIColor, _ second: UIColor) -> CGFloat {
  let lighter = max(relativeLuminance(first), relativeLuminance(second))
  let darker = min(relativeLuminance(first), relativeLuminance(second))
  return (lighter + 0.05) / (darker + 0.05)
}

private func relativeLuminance(_ color: UIColor) -> CGFloat {
  var red: CGFloat = 0
  var green: CGFloat = 0
  var blue: CGFloat = 0
  var alpha: CGFloat = 0
  let converted =
    color.cgColor.converted(
      to: CGColorSpace(name: CGColorSpace.sRGB)!, intent: .defaultIntent, options: nil
    )
    .flatMap { UIColor(cgColor: $0) } ?? color
  converted.getRed(&red, green: &green, blue: &blue, alpha: &alpha)
  return 0.2126 * linearized(red) + 0.7152 * linearized(green) + 0.0722 * linearized(blue)
}

private func linearized(_ channel: CGFloat) -> CGFloat {
  if channel <= 0.04045 {
    return channel / 12.92
  }
  return pow((channel + 0.055) / 1.055, 2.4)
}
