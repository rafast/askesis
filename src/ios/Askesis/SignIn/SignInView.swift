import SwiftUI

struct SignInView: View {
  @Bindable var session: UserSession

  var body: some View {
    ContentUnavailableView {
      Label("Askesis", systemImage: "figure.mind.and.body")
    } description: {
      VStack(spacing: 8) {
        Text("Your training, recovery and wellbeing in one place.")
        if let message = errorMessage {
          Text(message)
        }
      }
    } actions: {
      Button("Sign in") {
        Task { await session.signIn() }
      }
      .buttonStyle(.borderedProminent)
      .disabled(isSigningIn)
    }
  }

  private var isSigningIn: Bool {
    if case .signingIn = session.state {
      return true
    }
    return false
  }

  private var errorMessage: String? {
    if case .signedOut(let error) = session.state {
      return error?.message
    }
    return nil
  }
}
