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
    case signedIn
  }

  typealias OpenSheet = @MainActor (URL) async throws -> URL
  typealias Send = @Sendable (URLRequest) async throws -> (Data, URLResponse)

  private(set) var state: State = .restoring

  private let server: Server
  private let send: Send
  private let now: @Sendable () -> Date
  private let keeper: TokenKeeper

  init(
    server: Server = .current,
    store: TokenStore,
    send: Send? = nil,
    now: @escaping @Sendable () -> Date = { Date() }
  ) {
    self.server = server
    let send = send ?? Self.sendWithEphemeralSession
    self.send = send
    self.now = now
    self.keeper = TokenKeeper(server: server, store: store, send: send, now: now)
  }

  /// Reads the store only while restoring. The sign-in sheet also sends the
  /// app to the back and to the front, and an error must stay on the screen.
  /// When the session is signed in, a renewal may run; a failure is ignored
  /// so the home screen does not wait for the network.
  func resume() async {
    if case .restoring = state {
      if await keeper.restore() {
        state = .signedIn
      } else {
        state = .signedOut(nil)
      }
    }
    guard case .signedIn = state else {
      return
    }
    _ = try? await accessToken()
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
        let tokens = Tokens(json: data, receivedAt: now())
      else {
        state = .signedOut(.rejected)
        return
      }
      await keeper.keep(tokens)
      state = .signedIn
    } catch {
      if Self.isCanceledLogin(error) {
        state = .signedOut(nil)
      } else {
        state = .signedOut(.rejected)
      }
    }
  }

  func signOut() async {
    await keeper.signOut()
    state = .signedOut(nil)
  }

  func accessToken(refused: String? = nil) async throws -> String {
    do {
      return try await keeper.accessToken(refused: refused)
    } catch TokenKeeper.Failure.refused {
      if case .signedIn = state {
        state = .signedOut(.expired)
      }
      throw TokenKeeper.Failure.refused
    }
  }

  func userName() async -> String? {
    await keeper.userName()
  }

  /// The API client of this session. Every call carries the access token.
  var client: Client {
    Client(
      server: server.api,
      middlewares: [
        BearerToken { refused in
          try await self.accessToken(refused: refused)
        }
      ]
    )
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
