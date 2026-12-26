import Foundation
import Synchronization
import Testing

@testable import Askesis

private let fixedNow = Date(timeIntervalSince1970: 1_800_000_000)

private let currentTokens = Tokens(
  accessToken: "access",
  refreshToken: "refresh",
  idToken: "id",
  expiresAt: fixedNow.addingTimeInterval(31)
)

private let renewedJSON = Data(
  #"{"access_token":"new-access","refresh_token":"new-refresh","id_token":"new-id","expires_in":3600}"#
    .utf8)

private let renewedTokens = Tokens(
  accessToken: "new-access",
  refreshToken: "new-refresh",
  idToken: "new-id",
  expiresAt: fixedNow.addingTimeInterval(3600)
)

private let laterJSON = Data(
  #"{"access_token":"later-access","refresh_token":"later-refresh","id_token":"later-id","expires_in":3600}"#
    .utf8)

private let laterTokens = Tokens(
  accessToken: "later-access",
  refreshToken: "later-refresh",
  idToken: "later-id",
  expiresAt: fixedNow.addingTimeInterval(3600)
)

private let nextSessionTokens = Tokens(
  accessToken: "kept-access",
  refreshToken: "kept-refresh",
  idToken: "kept-id",
  expiresAt: fixedNow.addingTimeInterval(3600)
)

@Test func noTokensGiveSignedOut() async {
  let keeper = makeKeeper()

  await #expect(throws: TokenKeeper.Failure.signedOut) {
    try await keeper.accessToken()
  }
}

@Test func thirtyOneSecondsLeftSendsNothing() async throws {
  let store = MemoryTokenStore()
  store.save(currentTokens)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      Issue.record("renewal must not run with 31 seconds left")
      throw URLError(.badURL)
    }
  )
  #expect(await keeper.restore())

  let token = try await keeper.accessToken()

  #expect(token == "access")
  #expect(store.load() == currentTokens)
}

@Test(
  arguments: [30.0, 0.0, -1.0]
)
func thirtySecondsOrLessRenewsOnce(secondsLeft: Double) async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: secondsLeft))
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let token = try await keeper.accessToken()

  #expect(token == "new-access")
  #expect(requests.withLock { $0 } == 1)
}

@Test func renewalSendsTheThreeFieldsAndStoresTheFourNewValues() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 30))
  let keeper = makeKeeper(
    store: store,
    send: { request in
      #expect(request.httpMethod == "POST")
      #expect(request.url?.absoluteString == "http://localhost:1411/api/oidc/token")
      #expect(
        request.value(forHTTPHeaderField: "Content-Type")
          == "application/x-www-form-urlencoded")
      let body = String(data: request.httpBody ?? Data(), encoding: .utf8)
      #expect(body == "grant_type=refresh_token&client_id=askesis-ios&refresh_token=refresh")
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let token = try await keeper.accessToken()

  #expect(token == "new-access")
  #expect(store.load() == renewedTokens)
}

@Test func tenCallsAtTheSameTimeShareOneRenewal() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 0))
  let hold = Hold()
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      await hold.enterAndWait()
      try Task.checkCancellation()
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let calls = (0..<10).map { _ in
    Task { try await keeper.accessToken() }
  }
  await hold.waitUntilEntered(1)
  for _ in 0..<200 {
    await Task.yield()
  }
  #expect(requests.withLock { $0 } == 1)
  hold.release()

  var tokens: [String] = []
  for call in calls {
    tokens.append(try await call.value)
  }
  #expect(tokens == Array(repeating: "new-access", count: 10))
  #expect(requests.withLock { $0 } == 1)
  #expect(store.load() == renewedTokens)
}

@Test func invalidGrantDeletesTheTokensAndTheNextCallIsSignedOut() async {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 0))
  let keeper = makeKeeper(
    store: store,
    send: { _ in (Data(#"{"error":"invalid_grant"}"#.utf8), http(400)) }
  )
  #expect(await keeper.restore())

  await #expect(throws: TokenKeeper.Failure.refused) {
    try await keeper.accessToken()
  }
  #expect(store.load() == nil)

  await #expect(throws: TokenKeeper.Failure.signedOut) {
    try await keeper.accessToken()
  }
}

@Test(
  arguments: [
    KeepCase(status: 200, body: Data("<html>wifi</html>".utf8)),
    KeepCase(status: 400, body: Data(#"{"error":"invalid_request"}"#.utf8)),
    KeepCase(status: 400, body: Data()),
    KeepCase(status: 401, body: Data(#"{"error":"invalid_client"}"#.utf8)),
    KeepCase(status: 403, body: Data(#"{"error":"invalid_grant"}"#.utf8)),
    KeepCase(status: 502, body: Data("bad gateway".utf8)),
  ]
)
func answersThatAreNotInvalidGrantKeepTheTokens(keepCase: KeepCase) async {
  let store = MemoryTokenStore()
  let original = tokens(secondsLeft: 0)
  store.save(original)
  let keeper = makeKeeper(
    store: store,
    send: { _ in (keepCase.body, http(keepCase.status)) }
  )
  #expect(await keeper.restore())

  await #expect(throws: TokenKeeper.Failure.unreachable) {
    try await keeper.accessToken()
  }
  #expect(store.load() == original)
}

@Test func failureWithoutConnectionKeepsTheTokensAndTheNextCallRenews() async throws {
  let store = MemoryTokenStore()
  let original = tokens(secondsLeft: 0)
  store.save(original)
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      let attempt = requests.withLock { value -> Int in
        value += 1
        return value
      }
      if attempt == 1 {
        throw URLError(.notConnectedToInternet)
      }
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  await #expect(throws: TokenKeeper.Failure.unreachable) {
    try await keeper.accessToken()
  }
  #expect(store.load() == original)

  let token = try await keeper.accessToken()
  #expect(token == "new-access")
  #expect(store.load() == renewedTokens)
  #expect(requests.withLock { $0 } == 2)
}

@Test func lateSuccessAfterSignOutAndSignInLeavesTheNewSession() async throws {
  try await lateAnswerLeavesTheNewSession {
    (renewedJSON, http(200))
  }
}

@Test func lateRefusalAfterSignOutAndSignInLeavesTheNewSession() async throws {
  try await lateAnswerLeavesTheNewSession {
    (Data(#"{"error":"invalid_grant"}"#.utf8), http(400))
  }
}

@Test func lateConnectionFailureAfterSignOutAndSignInLeavesTheNewSession() async throws {
  try await lateAnswerLeavesTheNewSession { throw URLError(.networkConnectionLost) }
}

@Test func lateRenewalLeavesANewerInFlightRenewalAlone() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 0))
  let hold = Hold()
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      let attempt = requests.withLock { value -> Int in
        value += 1
        return value
      }
      await hold.enterAndWait()
      try Task.checkCancellation()
      if attempt == 1 {
        return (renewedJSON, http(200))
      }
      return (laterJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let first = Task { try await keeper.accessToken() }
  await hold.waitUntilEntered(1)

  await keeper.signOut()
  await keeper.keep(tokens(secondsLeft: 0, accessToken: "kept-access"))
  let second = Task { try await keeper.accessToken() }
  await hold.waitUntilEntered(2)

  hold.releaseOne()
  _ = await first.result
  #expect(store.load()?.accessToken == "kept-access")

  let third = Task { try await keeper.accessToken() }
  for _ in 0..<200 {
    await Task.yield()
  }
  #expect(requests.withLock { $0 } == 2)

  hold.release()
  #expect(try await second.value == "later-access")
  #expect(try await third.value == "later-access")
  #expect(store.load() == laterTokens)
}

@Test func cancelingTheCallerDoesNotCancelTheRenewal() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 0))
  let hold = Hold()
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      await hold.enterAndWait()
      try Task.checkCancellation()
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let caller = Task { try await keeper.accessToken() }
  await hold.waitUntilEntered(1)
  caller.cancel()
  hold.release()
  _ = await caller.result

  var spins = 0
  while store.load() != renewedTokens && spins < 10_000 {
    await Task.yield()
    spins += 1
  }
  #expect(store.load() == renewedTokens)
  #expect(requests.withLock { $0 } == 1)
  #expect(try await keeper.accessToken() == "new-access")
}

private func lateAnswerLeavesTheNewSession(
  answer: @escaping @Sendable () throws -> (Data, URLResponse)
) async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 0))
  let hold = Hold()
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      await hold.enterAndWait()
      try Task.checkCancellation()
      return try answer()
    }
  )
  #expect(await keeper.restore())

  let first = Task { try await keeper.accessToken() }
  await hold.waitUntilEntered(1)
  await keeper.signOut()
  await keeper.keep(nextSessionTokens)
  hold.release()
  await #expect(throws: TokenKeeper.Failure.signedOut) {
    try await first.value
  }

  #expect(store.load() == nextSessionTokens)
  #expect(try await keeper.accessToken() == "kept-access")
}

@Test func refusedTokenWithAnHourLeftIsRenewed() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 3600))
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let token = try await keeper.accessToken(refused: "access")

  #expect(token == "new-access")
  #expect(requests.withLock { $0 } == 1)
  #expect(store.load() == renewedTokens)
}

@Test func aNewerTokenIsReturnedWithoutARequestWhenTheOldOneWasRefused() async throws {
  let store = MemoryTokenStore()
  store.save(renewedTokens)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      Issue.record("renewal must not run when the current token is already newer")
      throw URLError(.badURL)
    }
  )
  #expect(await keeper.restore())

  let token = try await keeper.accessToken(refused: "access")

  #expect(token == "new-access")
  #expect(store.load() == renewedTokens)
}

@Test func twoRefusalsOfTheSameOldTokenShareOneRenewal() async throws {
  let store = MemoryTokenStore()
  store.save(tokens(secondsLeft: 3600))
  let hold = Hold()
  let requests = Mutex(0)
  let keeper = makeKeeper(
    store: store,
    send: { _ in
      requests.withLock { $0 += 1 }
      await hold.enterAndWait()
      try Task.checkCancellation()
      return (renewedJSON, http(200))
    }
  )
  #expect(await keeper.restore())

  let first = Task { try await keeper.accessToken(refused: "access") }
  let second = Task { try await keeper.accessToken(refused: "access") }
  await hold.waitUntilEntered(1)
  for _ in 0..<200 {
    await Task.yield()
  }
  #expect(requests.withLock { $0 } == 1)
  hold.release()

  #expect(try await first.value == "new-access")
  #expect(try await second.value == "new-access")
  #expect(requests.withLock { $0 } == 1)
}

private func makeKeeper(
  store: MemoryTokenStore = MemoryTokenStore(),
  send: @escaping UserSession.Send = { _ in
    Issue.record("send must not run")
    throw URLError(.badURL)
  },
  now: @escaping @Sendable () -> Date = { fixedNow }
) -> TokenKeeper {
  TokenKeeper(server: .local, store: store, send: send, now: now)
}

private func tokens(secondsLeft: Double, accessToken: String = "access") -> Tokens {
  Tokens(
    accessToken: accessToken,
    refreshToken: "refresh",
    idToken: "id",
    expiresAt: fixedNow.addingTimeInterval(secondsLeft)
  )
}

struct KeepCase: Sendable {
  var status: Int
  var body: Data
}

/// Holds `send` until the test releases it, so overlapping calls can meet.
final class Hold: Sendable {
  private struct State {
    var entered = 0
    var released = false
    var waiters: [CheckedContinuation<Void, Never>] = []
  }

  private let state = Mutex(State())

  func enterAndWait() async {
    await withCheckedContinuation { continuation in
      let resumeNow = state.withLock { current -> Bool in
        current.entered += 1
        if current.released {
          return true
        }
        current.waiters.append(continuation)
        return false
      }
      if resumeNow {
        continuation.resume()
      }
    }
  }

  func waitUntilEntered(_ count: Int) async {
    var spins = 0
    while state.withLock({ $0.entered < count }) && spins < 10_000 {
      await Task.yield()
      spins += 1
    }
  }

  func releaseOne() {
    let waiter = state.withLock { current -> CheckedContinuation<Void, Never>? in
      guard !current.waiters.isEmpty else {
        return nil
      }
      return current.waiters.removeFirst()
    }
    waiter?.resume()
  }

  func release() {
    let waiters = state.withLock { current -> [CheckedContinuation<Void, Never>] in
      current.released = true
      let pending = current.waiters
      current.waiters = []
      return pending
    }
    for waiter in waiters {
      waiter.resume()
    }
  }
}
