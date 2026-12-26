import AuthenticationServices
import Foundation

/// Sign-in state of the app. Tokens are kept in the `TokenStore`.
@MainActor
@Observable
final class UserSession {
  enum State: Equatable {
    case restoring
    case signedOut(SignInError?)
    case signingIn
    case signedIn(Tokens)
  }

  typealias OpenSheet = @MainActor (URL) async throws -> URL
  typealias Send = @Sendable (URLRequest) async throws -> (Data, URLResponse)

  private(set) var state: State = .restoring

  private let server: Server
  private let store: TokenStore
  private let send: Send

  init(
    server: Server = .current,
    store: TokenStore,
    send: Send? = nil
  ) {
    self.server = server
    self.store = store
    self.send = send ?? Self.sendWithEphemeralSession
  }

  /// Reads the store only while restoring. The sign-in sheet also sends the
  /// app to the back and to the front, and an error must stay on the screen.
  func resume() {
    guard case .restoring = state else {
      return
    }
    if let tokens = store.load() {
      state = .signedIn(tokens)
    } else {
      state = .signedOut(nil)
    }
  }

  func signIn(openSheet: OpenSheet) async {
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
        let tokens = Tokens(json: data, receivedAt: Date())
      else {
        state = .signedOut(.rejected)
        return
      }
      store.save(tokens)
      state = .signedIn(tokens)
    } catch {
      if Self.isCanceledLogin(error) {
        state = .signedOut(nil)
      } else {
        state = .signedOut(.rejected)
      }
    }
  }

  func signOut() {
    store.delete()
    state = .signedOut(nil)
  }

  /// Writes nothing to disk: the session uses the ephemeral configuration.
  nonisolated static func sendWithEphemeralSession(
    _ request: URLRequest
  ) async throws -> (Data, URLResponse) {
    try await URLSession(configuration: .ephemeral).data(for: request)
  }

  nonisolated static func isCanceledLogin(_ error: Error) -> Bool {
    (error as? ASWebAuthenticationSessionError)?.code == .canceledLogin
  }
}
