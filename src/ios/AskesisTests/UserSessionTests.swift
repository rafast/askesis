import AuthenticationServices
import Foundation
import Testing

@testable import Askesis

private let validTokens = Data(
  #"{"access_token":"access","refresh_token":"refresh","id_token":"id"}"#.utf8)

@MainActor
@Test func validAnswerAndExchangeSignsInWithTheThreeTokens() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url) },
    send: { _ in (validTokens, http(200)) }
  )

  await session.signIn()

  #expect(
    session.state
      == .signedIn(
        Tokens(accessToken: "access", refreshToken: "refresh", idToken: "id")))
}

@MainActor
@Test func closingTheSheetSignsOutWithoutAMessage() async {
  let session = UserSession(
    server: .local,
    openSheet: { _ in throw ASWebAuthenticationSessionError(.canceledLogin) },
    send: { _ in
      Issue.record("exchange must not run after cancel")
      throw URLError(.badURL)
    }
  )

  await session.signIn()

  #expect(session.state == .signedOut(nil))
}

@MainActor
@Test func exchangeWithNoAnswerIsUnreachable() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url) },
    send: { _ in throw URLError(.notConnectedToInternet) }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.unreachable))
  #expect(
    SignInError.unreachable.message
      == "Could not reach the sign-in server. Check your connection and try again.")
}

@MainActor
@Test func anotherStateNeverReachesTheExchange() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url, state: "other-state") },
    send: { _ in
      Issue.record("exchange must not run when the state does not match")
      throw URLError(.badURL)
    }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func missingCodeIsRejected() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url, code: nil) },
    send: { _ in
      Issue.record("exchange must not run without a code")
      throw URLError(.badURL)
    }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.rejected))
  #expect(SignInError.rejected.message == "Sign-in failed. Try again.")
}

@MainActor
@Test func statusOtherThan200IsRejected() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url) },
    send: { _ in (validTokens, http(400)) }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func status500WithValidTokensIsRejected() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url) },
    send: { _ in (validTokens, http(500)) }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func answerWithoutTheThreeTokensIsRejected() async {
  let session = UserSession(
    server: .local,
    openSheet: { url in callback(for: url) },
    send: { _ in
      (Data(#"{"access_token":"access"}"#.utf8), http(200))
    }
  )

  await session.signIn()

  #expect(session.state == .signedOut(.rejected))
}

@MainActor
@Test func secondTapWhileSigningInOpensNoSecondSheet() async {
  let gate = SheetGate()
  var opens = 0
  let session = UserSession(
    server: .local,
    openSheet: { _ in
      opens += 1
      await gate.waitUntilReleased()
      throw ASWebAuthenticationSessionError(.canceledLogin)
    },
    send: { _ in
      Issue.record("exchange must not run")
      throw URLError(.badURL)
    }
  )

  async let first: Void = session.signIn()
  await gate.waitUntilOpened()
  await session.signIn()

  #expect(opens == 1)
  #expect(session.state == .signingIn)

  gate.release()
  await first
  #expect(session.state == .signedOut(nil))
}

@MainActor
private final class SheetGate {
  private var opened = false
  private var released = false
  private var openedWaiters: [CheckedContinuation<Void, Never>] = []
  private var releasedWaiters: [CheckedContinuation<Void, Never>] = []

  func waitUntilOpened() async {
    if opened { return }
    await withCheckedContinuation { openedWaiters.append($0) }
  }

  func waitUntilReleased() async {
    opened = true
    for waiter in openedWaiters {
      waiter.resume()
    }
    openedWaiters.removeAll()
    if released { return }
    await withCheckedContinuation { releasedWaiters.append($0) }
  }

  func release() {
    released = true
    for waiter in releasedWaiters {
      waiter.resume()
    }
    releasedWaiters.removeAll()
  }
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
