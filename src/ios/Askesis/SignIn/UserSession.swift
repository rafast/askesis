import AuthenticationServices
import Foundation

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
  private let send: Send

  init(
    server: Server = .current,
    send: Send? = nil
  ) {
    self.server = server
    self.send = send ?? Self.sendWithEphemeralSession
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
    (error as? ASWebAuthenticationSessionError)?.code == .canceledLogin
  }
}
