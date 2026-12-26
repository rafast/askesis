import SwiftUI

/// Signs the user out. The home screen and the unavailable screen use the
/// symbol; the no-access screen uses the filled style of Sign in.
struct SignOutButton: View {
  var session: UserSession
  var prominent = false

  var body: some View {
    if prominent {
      Button("Sign out") {
        Task { await session.signOut() }
      }
      .buttonStyle(.borderedProminent)
      .controlSize(.large)
      .font(.title3.bold())
    } else {
      Button("Sign out", systemImage: "rectangle.portrait.and.arrow.right") {
        Task { await session.signOut() }
      }
    }
  }
}
