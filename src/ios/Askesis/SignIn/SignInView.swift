import AuthenticationServices
import SwiftUI

struct SignInView: View {
  @Bindable var session: UserSession
  @Environment(\.webAuthenticationSession) private var webAuthenticationSession

  var body: some View {
    ViewThatFits(in: .vertical) {
      content(showsSymbol: true)
      ScrollView {
        content(showsSymbol: false)
      }
    }
    .screenBackground()
  }

  private func content(showsSymbol: Bool) -> some View {
    VStack(spacing: 0) {
      Spacer(minLength: 0)
      if showsSymbol {
        GrowthRings()
          .frame(minHeight: 130, idealHeight: 130, maxHeight: 354)
      }
      texts
      Spacer(minLength: 24)
      Button {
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
      } label: {
        Text("Sign in")
          .frame(maxWidth: .infinity)
      }
      .filledButton()
      .padding(.horizontal, 24)
      .padding(.bottom, 16)
      .disabled(isSigningIn)
    }
  }

  private var texts: some View {
    VStack(spacing: 8) {
      Text("Askesis")
        .mainSentence()
        .accessibilityAddTraits(.isHeader)
      Text("Your training, recovery and wellbeing in one place.")
      if let message = errorMessage {
        Text(message)
      }
    }
    .multilineTextAlignment(.center)
    .foregroundStyle(Color(.secondaryText))
    .fixedSize(horizontal: false, vertical: true)
    .padding(.horizontal, 24)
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
