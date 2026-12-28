import AuthenticationServices
import SwiftUI

struct SignInView: View {
  @Bindable var session: UserSession
  @Environment(\.webAuthenticationSession) private var webAuthenticationSession

  var body: some View {
    ContentUnavailableView {
      Label {
        Text("Askesis")
          .mainSentence()
      } icon: {
        Image(systemName: "figure.mind.and.body")
          .foregroundStyle(Color(.accent))
      }
    } description: {
      VStack(spacing: 8) {
        Text("Your training, recovery and wellbeing in one place.")
        if let message = errorMessage {
          Text(message)
        }
      }
      .foregroundStyle(Color(.secondaryText))
    } actions: {
      Button("Sign in") {
        Task {
          await session.signIn { url in
            try await webAuthenticationSession.authenticate(
              using: url,
              callback: .customScheme("askesis"),
              preferredBrowserSession: .ephemeral,
              additionalHeaderFields: [:]
            )
          }
        }
      }
      .filledButton()
      .disabled(isSigningIn)
    }
    .screenBackground()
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
