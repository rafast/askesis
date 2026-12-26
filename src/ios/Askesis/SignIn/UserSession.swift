import AuthenticationServices
import Foundation
import UIKit

/// Sign-in state of the app. Tokens stay in memory.
@MainActor
@Observable
final class UserSession {
  enum State: Equatable {
    case signedOut(SignInError?)
    case signingIn
    case signedIn(Tokens)
  }

  typealias OpenSheet = @MainActor (URL) async throws -> URL
  typealias Send = @Sendable (URLRequest) async throws -> (Data, URLResponse)

  private(set) var state: State = .signedOut(nil)

  private let server: Server
  private let openSheet: OpenSheet
  private let send: Send
  private let sheet = SignInSheet()

  init(
    server: Server = .current,
    openSheet: OpenSheet? = nil,
    send: Send? = nil
  ) {
    self.server = server
    let sheet = self.sheet
    self.openSheet = openSheet ?? { url in try await sheet.open(url) }
    self.send = send ?? Self.sendWithEphemeralSession
  }

  func signIn() async {
    if case .signingIn = state {
      return
    }
    state = .signingIn
    let request = SignInRequest(server: server)
    do {
      let callback = try await openSheet(request.authorizationURL)
      guard let code = request.authorizationCode(from: callback) else {
        state = .signedOut(.rejected)
        return
      }
      let data: Data
      let response: URLResponse
      do {
        (data, response) = try await send(request.tokenRequest(code: code))
      } catch {
        state = .signedOut(.unreachable)
        return
      }
      guard let http = response as? HTTPURLResponse,
        http.statusCode == 200,
        let tokens = Tokens(json: data)
      else {
        state = .signedOut(.rejected)
        return
      }
      state = .signedIn(tokens)
    } catch {
      if Self.isCanceledLogin(error) {
        state = .signedOut(nil)
      } else {
        state = .signedOut(.rejected)
      }
    }
  }

  /// Writes nothing to disk: the session uses the ephemeral configuration.
  nonisolated static func sendWithEphemeralSession(
    _ request: URLRequest
  ) async throws -> (Data, URLResponse) {
    try await URLSession(configuration: .ephemeral).data(for: request)
  }

  nonisolated static func isCanceledLogin(_ error: Error) -> Bool {
    if let error = error as? ASWebAuthenticationSessionError {
      return error.code == .canceledLogin
    }
    let nsError = error as NSError
    return nsError.domain == ASWebAuthenticationSessionErrorDomain
      && nsError.code == ASWebAuthenticationSessionError.Code.canceledLogin.rawValue
  }
}

/// Opens Pocket ID in the private system sheet.
@MainActor
private final class SignInSheet: NSObject, ASWebAuthenticationPresentationContextProviding {
  private var session: ASWebAuthenticationSession?

  func open(_ url: URL) async throws -> URL {
    try await withCheckedThrowingContinuation { continuation in
      let session = ASWebAuthenticationSession(
        url: url,
        callback: .customScheme("askesis")
      ) { callbackURL, error in
        if let error {
          continuation.resume(throwing: error)
        } else if let callbackURL {
          continuation.resume(returning: callbackURL)
        } else {
          continuation.resume(throwing: SignInError.rejected)
        }
      }
      session.prefersEphemeralWebBrowserSession = true
      session.presentationContextProvider = self
      self.session = session
      if !session.start() {
        self.session = nil
        continuation.resume(throwing: SignInError.rejected)
      }
    }
  }

  func presentationAnchor(
    for session: ASWebAuthenticationSession
  ) -> ASPresentationAnchor {
    let scenes = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
    let windows = scenes.flatMap(\.windows)
    if let window = windows.first(where: \.isKeyWindow) ?? windows.first {
      return window
    }
    return ASPresentationAnchor(windowScene: scenes[0])
  }
}
