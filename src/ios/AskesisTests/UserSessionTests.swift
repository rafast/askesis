import AuthenticationServices
import Foundation
import Synchronization
import Testing

@testable import Askesis

private let validTokens = Data(
  #"{"access_token":"access","refresh_token":"refresh","id_token":"id","expires_in":3600}"#
    .utf8)

private let renewedTokens = Data(
  #"{"access_token":"new-access","refresh_token":"new-refresh","id_token":"new-id","expires_in":3600}"#
    .utf8)

private let fixedNow = Date(timeIntervalSince1970: 1_800_000_000)

private let storedTokens = Tokens(
  accessToken: "access",
  refreshToken: "refresh",
  idToken: "id",
  expiresAt: Date(timeIntervalSince1970: 1_800_003_600)
)

private let endedTokens = Tokens(
  accessToken: "access",
  refreshToken: "refresh",
  idToken: "id",
  expiresAt: fixedNow
)

@MainActor
@Test func validAnswerAndExchangeSignsInWithTheThreeTokens() async throws {
  let store = MemoryTokenStore()
  let session = makeSession(
    store: store,
    send: { _ in (validTokens, http(200)) }
  )
  await session.resume()

  await session.signIn { url in callback(for: url) }

  let saved = try #require(store.load())
  #expect(saved.accessToken == "access")
  #expect(saved.refreshToken == "refresh")
  #expect(saved.idToken == "id")
  #expect(saved.expiresAt == fixedNow.addingTimeInterval(3600))
  #expect(session.state == .signedIn)
}

@MainActor
@Test func resumeWithStoredTokensSignsIn() async {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)

  await session.resume()

  #expect(session.state == .signedIn)
  #expect(store.load() == storedTokens)
}

@MainActor
@Test func resumeWithoutStoredTokensSignsOut() async {
  let session = makeSession()

  await session.resume()

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func resumeAfterARejectedSignInKeepsTheError() async {
  let session = makeSession(
    send: { _ in (validTokens, http(400)) }
  )
  await session.resume()
  await session.signIn { url in callback(for: url) }

  await session.resume()

  #expect(session.state == .signedOut(.rejected))
  #expect(SignInError.rejected.message == "Sign-in failed. Try again.")
}

@MainActor
@Test func resumeWhileSignedInDoesNothing() async {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)
  await session.resume()
  store.delete()

  await session.resume()

  #expect(session.state == .signedIn)
}

@MainActor
@Test func resumeWhileSigningInDoesNothing() async {
  let session = makeSession(
    send: { _ in
      Issue.record("exchange must not run")
      throw URLError(.badURL)
    }
  )
  await session.resume()

  await session.signIn { _ in
    await session.resume()
    #expect(session.state == .signingIn)
    throw ASWebAuthenticationSessionError(.canceledLogin)
  }

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func signOutDeletesTheTokensAndSignsOut() async {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let session = makeSession(store: store)
  await session.resume()

  await session.signOut()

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
  await session.resume()

  await session.signIn { _ in throw ASWebAuthenticationSessionError(.canceledLogin) }

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func exchangeWithNoAnswerIsUnreachable() async {
  let session = makeSession(
    send: { _ in throw URLError(.notConnectedToInternet) }
  )
  await session.resume()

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
  await session.resume()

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
  await session.resume()

  await session.signIn { url in callback(for: url, code: nil) }

  #expect(session.state == .signedOut(.rejected))
  #expect(SignInError.rejected.message == "Sign-in failed. Try again.")
}

@MainActor
@Test func statusOtherThan200IsRejected() async {
  let session = makeSession(
    send: { _ in (validTokens, http(400)) }
  )
  await session.resume()

  await session.signIn { url in callback(for: url) }

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func status500WithValidTokensIsRejected() async {
  let session = makeSession(
    send: { _ in (validTokens, http(500)) }
  )
  await session.resume()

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
  await session.resume()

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
  await session.resume()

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
@Test func resumeWithARefusedRenewalShowsTheExpiredMessage() async {
  let store = MemoryTokenStore()
  store.save(endedTokens)
  let session = makeSession(
    store: store,
    send: { _ in (Data(#"{"error":"invalid_grant"}"#.utf8), http(400)) }
  )

  await session.resume()

  #expect(session.state == .signedOut(.expired))
  #expect(SignInError.expired.message == "Your session ended. Sign in again.")
  #expect(store.load() == nil)
}

@MainActor
@Test func resumeWithoutConnectionStaysSignedIn() async {
  let store = MemoryTokenStore()
  store.save(endedTokens)
  let session = makeSession(
    store: store,
    send: { _ in throw URLError(.notConnectedToInternet) }
  )

  await session.resume()

  #expect(session.state == .signedIn)
  #expect(store.load() == endedTokens)
}

@MainActor
@Test func secondResumeRenewsATokenThatEndedMeanwhile() async throws {
  let store = MemoryTokenStore()
  store.save(storedTokens)
  let clock = TestClock(fixedNow)
  let requests = Mutex(0)
  let session = makeSession(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      return (renewedTokens, http(200))
    },
    now: { clock.now() }
  )

  await session.resume()
  #expect(requests.withLock { $0 } == 0)
  #expect(session.state == .signedIn)

  clock.set(storedTokens.expiresAt)
  await session.resume()

  #expect(requests.withLock { $0 } == 1)
  #expect(session.state == .signedIn)
  let saved = try #require(store.load())
  #expect(saved.accessToken == "new-access")
  #expect(saved.refreshToken == "new-refresh")
  #expect(saved.idToken == "new-id")
  #expect(saved.expiresAt == storedTokens.expiresAt.addingTimeInterval(3600))
}

@MainActor
private func makeSession(
  store: MemoryTokenStore = MemoryTokenStore(),
  send: UserSession.Send? = nil,
  now: @escaping @Sendable () -> Date = { fixedNow }
) -> UserSession {
  UserSession(server: .local, store: store, send: send, now: now)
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

func http(_ status: Int) -> HTTPURLResponse {
  HTTPURLResponse(
    url: URL(string: "http://localhost:1411/api/oidc/token")!,
    statusCode: status,
    httpVersion: nil,
    headerFields: nil
  )!
}

final class TestClock: Sendable {
  private let instant: Mutex<Date>

  init(_ date: Date) {
    instant = Mutex(date)
  }

  func now() -> Date {
    instant.withLock { $0 }
  }

  func set(_ date: Date) {
    instant.withLock { $0 = date }
  }
}
