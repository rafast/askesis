import Foundation

/// Owns the tokens of the signed-in user. Screens never see the refresh token.
actor TokenKeeper {
  enum Failure: Error, Equatable {
    case signedOut
    case refused
    case unreachable
  }

  private let server: Server
  private let store: TokenStore
  private let send: UserSession.Send
  private let now: @Sendable () -> Date

  private var tokens: Tokens?
  private var renewal: Task<String, Error>?
  private var renewalID = 0

  init(
    server: Server,
    store: TokenStore,
    send: @escaping UserSession.Send,
    now: @escaping @Sendable () -> Date
  ) {
    self.server = server
    self.store = store
    self.send = send
    self.now = now
  }

  /// Reads the store, and says if there are tokens.
  func restore() -> Bool {
    tokens = store.load()
    return tokens != nil
  }

  func keep(_ new: Tokens) {
    tokens = new
    store.save(new)
    clearRenewal()
  }

  func signOut() {
    tokens = nil
    store.delete()
    clearRenewal()
  }

  func userName() -> String? {
    tokens?.userName
  }

  /// Returns a usable access token. When `refused` is the current token, the
  /// keeper renews even if time remains. A newer token is returned as it is.
  func accessToken(refused: String? = nil) async throws -> String {
    guard let current = tokens else {
      throw Failure.signedOut
    }
    if let refused, current.accessToken != refused {
      return current.accessToken
    }
    let mustRenew =
      current.expiresAt.timeIntervalSince(now()) <= 30
      || refused == current.accessToken
    if !mustRenew {
      return current.accessToken
    }
    if let renewal {
      return try await renewal.value
    }

    let startedWith = current
    let id = renewalID
    let task = Task<String, Error> {
      do {
        let token = try await self.renew(startedWith: startedWith)
        self.finishRenewal(id)
        return token
      } catch {
        self.finishRenewal(id)
        throw error
      }
    }
    renewal = task
    return try await task.value
  }

  /// Renews with the refresh token. The answer is ignored when the tokens
  /// changed while Pocket ID was answering, including after a new sign-in.
  private func renew(startedWith: Tokens) async throws -> String {
    let request = server.tokenRequest([
      ("grant_type", "refresh_token"),
      ("client_id", SignInRequest.clientID),
      ("refresh_token", startedWith.refreshToken),
    ])

    let data: Data
    let response: URLResponse
    do {
      (data, response) = try await send(request)
    } catch {
      try rejectIfTokensChanged(startedWith)
      throw Failure.unreachable
    }

    try rejectIfTokensChanged(startedWith)

    guard let http = response as? HTTPURLResponse else {
      throw Failure.unreachable
    }
    if http.statusCode == 400, isInvalidGrant(data) {
      tokens = nil
      store.delete()
      throw Failure.refused
    }
    guard http.statusCode == 200, let renewed = Tokens(json: data, receivedAt: now())
    else {
      throw Failure.unreachable
    }
    tokens = renewed
    store.save(renewed)
    return renewed.accessToken
  }

  private func rejectIfTokensChanged(_ startedWith: Tokens) throws {
    guard tokens == startedWith else {
      throw Failure.signedOut
    }
  }

  private func isInvalidGrant(_ data: Data) -> Bool {
    struct Payload: Decodable {
      var error: String?
    }
    return (try? JSONDecoder().decode(Payload.self, from: data))?.error == "invalid_grant"
  }

  private func clearRenewal() {
    renewal = nil
    renewalID += 1
  }

  /// A late renewal must not drop a newer in-flight renewal.
  private func finishRenewal(_ id: Int) {
    if renewalID == id {
      renewal = nil
    }
  }
}
