import SwiftUI

extension View {
  /// The one filled button of a screen or a card.
  func filledButton() -> some View {
    buttonStyle(.borderedProminent)
      .controlSize(.large)
      .font(.headline)
      .tint(Color(.accentFill))
      .foregroundStyle(Color(.onAccentFill))
  }

  /// The main sentence of a screen, or the title of a proposal.
  func mainSentence() -> some View {
    font(.title)
      .fontWeight(.regular)
      .fontDesign(.serif)
      .foregroundStyle(Color(.text))
  }

  /// Fills the screen and puts `background` behind it.
  func screenBackground() -> some View {
    frame(maxWidth: .infinity, maxHeight: .infinity)
      .background(Color(.background))
  }
}
