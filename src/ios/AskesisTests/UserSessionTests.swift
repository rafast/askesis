import AuthenticationServices
import Foundation
import Testing

@testable import Askesis

private let validTokens = Data(
  #"{"access_token":"access","refresh_token":"refresh","id_token":"id","expires_in":3600}"#
    .utf8)

private let storedTokens = Tokens(
  accessToken: "access",
  refreshToken: "refresh",
  idToken: "id",
  expiresAt: Date(timeIntervalSince1970: 1_800_003_600)
)

@MainActor
@Test func validAnswerAndExchangeSignsInWithTheThreeTokens() async throws {
  let store = MemoryTokenStore()
  let session = makeSession(
    store: store,
    send: { _ in (validTokens, http(200)) }
  )
  session.resume()

  let before = Date()
  await session.signIn { url in callback(for: url) }
  let after = Date()

  let saved = try #require(store.load())
  #expect(saved.accessToken == "access")
  #expect(saved.refreshToken == "refresh")
  #expect(saved.idToken == "id")
  #expect(saved.expiresAt >= before.addingTimeInterval(3600))
  #expect(saved.expiresAt <= after.addingTimeInterval(3600))
  #expect(session.state == .signedIn(saved))
}

@MainActor
@Test func resumeWithStoredTokensSignsIn() {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)

  session.resume()

  #expect(session.state == .signedIn(storedTokens))
}

@MainActor
@Test func resumeWithoutStoredTokensSignsOut() {
  let session = makeSession()

  session.resume()

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func resumeAfterARejectedSignInKeepsTheError() async {
  let session = makeSession(
    send: { _ in (validTokens, http(400)) }
  )
  session.resume()
  await session.signIn { url in callback(for: url) }

  session.resume()

  #expect(session.state == .signedOut(.rejected))
  #expect(SignInError.rejected.message == "Sign-in failed. Try again.")
}

@MainActor
@Test func resumeWhileSignedInDoesNothing() {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)
  session.resume()
  store.delete()

  session.resume()

  #expect(session.state == .signedIn(storedTokens))
}

@MainActor
@Test func resumeWhileSigningInDoesNothing() async {
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run")
      throw URLError(.badURL)
    }
  )
  session.resume()

  await session.signIn { _ in
    session.resume()
    #expect(session.state == .signingIn)
    throw ASWebAuthenticationSessionError(.canceledLogin)
  }

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func signOutDeletesTheTokensAndSignsOut() {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)
  session.resume()

  session.signOut()

  #expect(store.load() == nil)
  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func closingTheSheetSignsOutWithoutAMessage() async {
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run after cancel")
      throw URLError(.badURL)
    }
  )
  session.resume()

  await session.signIn { _ in throw ASWebAuthenticationSessionError(.canceledLogin) }

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func exchangeWithNoAnswerIsUnreachable() async {
  let session = makeSession(
    send: { _ in throw URLError(.notConnectedToInternet) }
  )
  session.resume()

  await session.signIn { url in callback(for: url) }

  #expect(session.state == .signedOut(.unreachable))
  #expect(
    SignInError.unreachable.message
      == "Could not reach the sign-in server. Check your connection and try again.")
}

@MainActor
@Test func anotherStateNeverReachesTheExchange() async {
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run when the state does not match")
      throw URLError(.badURL)
    }
  )
  session.resume()

  await session.signIn { url in callback(for: url, state: "other-state") }

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func missingCodeIsRejected() async {
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run without a code")
      throw URLError(.badURL)
    }
  )
  session.resume()

  await session.signIn { url in callback(for: url, code: nil) }

  #expect(session.state == .signedOut(.rejected))
  #expect(SignInError.rejected.message == "Sign-in failed. Try again.")
}

@MainActor
@Test func statusOtherThan200IsRejected() async {
  let session = makeSession(
    send: { _ in (validTokens, http(400)) }
  )
  session.resume()

  await session.signIn { url in callback(for: url) }

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func status500WithValidTokensIsRejected() async {
  let session = makeSession(
    send: { _ in (validTokens, http(500)) }
  )
  session.resume()

  await session.signIn { url in callback(for: url) }

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func answerWithoutTheThreeTokensIsRejected() async {
  let session = makeSession(
    send: { _ in
      (Data(#"{"access_token":"access","expires_in":3600}"#.utf8), http(200))
    }
  )
  session.resume()

  await session.signIn { url in callback(for: url) }

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func secondTapWhileSigningInOpensNoSecondSheet() async {
  var opens = 0
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run")
      throw URLError(.badURL)
    }
  )
  session.resume()

  await session.signIn { _ in
    opens += 1
    await session.signIn { _ in
      Issue.record("second sheet must not open")
      throw ASWebAuthenticationSessionError(.canceledLogin)
    }
    throw ASWebAuthenticationSessionError(.canceledLogin)
  }

  #expect(opens == 1)
  #expect(session.state == .signedOut(nil))
}

@MainActor
private func makeSession(
  store: MemoryTokenStore = MemoryTokenStore(),
  send: UserSession.Send? = nil
) -> UserSession {
  UserSession(server: .local, store: store, send: send)
}

private func callback(for authorize: URL, code: String? = "auth-code", state: String? = nil)
  -> URL
{
  let sent =
    URLComponents(url: authorize, resolvingAgainstBaseURL: false)?
    .queryItems?.first { $0.name == "state" }?.value
  var items: [URLQueryItem] = [
    URLQueryItem(name: "state", value: state ?? sent)
  ]
  if let code {
    items.insert(URLQueryItem(name: "code", value: code), at: 0)
  }
  var components = URLComponents()
  components.scheme = "askesis"
  components.host = "sign-in"
  components.queryItems = items
  return components.url!
}

private func http(_ status: Int) -> HTTPURLResponse {
  HTTPURLResponse(
    url: URL(string: "http://localhost:1411/api/oidc/token")!,
    statusCode: status,
    httpVersion: nil,
    headerFields: nil
  )!
}
