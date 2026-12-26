import Foundation
import Testing

@testable import Askesis

@MainActor
@Test func noAnswerYetIsChecking() {
  let check = makeCheck(FakeAPI())
  #expect(check.state == .checking)
}

@MainActor
@Test func contractJSONAllowsTheUser() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let check = makeCheck(api, name: "Test")

  await check.run()

  #expect(check.state == .allowed(name: "Test"))
}

@MainActor
@Test func apiForbiddenIsNotAllowed() async {
  let api = FakeAPI()
  api.enqueue(
    .status(403, contentType: "application/problem+json", body: #"{"status":403}"#))
  let check = makeCheck(api)

  await check.run()

  #expect(check.state == .notAllowed)
}

@MainActor
@Test(
  arguments: [
    FakeAPI.Answer.status(401, contentType: "application/problem+json", body: "{}"),
    FakeAPI.Answer.status(403, contentType: "text/html", body: "<html>no</html>"),
    FakeAPI.Answer.status(500, contentType: "application/problem+json", body: "{}"),
    FakeAPI.Answer.status(502, contentType: "text/plain", body: "bad gateway"),
    FakeAPI.Answer.status(200, contentType: "text/html", body: "<html>wifi</html>"),
    FakeAPI.Answer.status(403, contentType: "text/html", body: "<html>cloudflare</html>"),
    FakeAPI.Answer.status(500, contentType: "text/html", body: "<html>error</html>"),
    FakeAPI.Answer.status(502, contentType: "text/html", body: "<html>bad gateway</html>"),
    FakeAPI.Answer.failure,
  ]
)
func anythingElseIsUnavailable(answer: FakeAPI.Answer) async {
  let api = FakeAPI()
  api.enqueue(answer)
  let check = makeCheck(api)

  await check.run()

  #expect(check.state == .unavailable)
}

@MainActor
@Test func afterAFailureWithoutConnectionRunningAgainAllows() async {
  let api = FakeAPI()
  api.enqueue(.failure)
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let check = makeCheck(api, name: "Test")

  await check.run()
  #expect(check.state == .unavailable)

  await check.run()
  #expect(check.state == .allowed(name: "Test"))
}

@MainActor
@Test func fromAllowedTheHomeScreenStaysWhileTheAppAsksAgain() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let check = makeCheck(api, name: "Test")
  await check.run()

  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let hold = api.holdNext()
  let again = Task { await check.run() }
  await hold.waitUntilEntered(1)
  #expect(check.state == .allowed(name: "Test"))
  hold.release()
  await again.value
  #expect(check.state == .allowed(name: "Test"))
}

@MainActor
@Test func fromAllowedA502KeepsTheHomeScreen() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  api.enqueue(.status(502, contentType: "text/plain", body: "bad gateway"))
  let check = makeCheck(api, name: "Test")

  await check.run()
  await check.run()

  #expect(check.state == .allowed(name: "Test"))
}

@MainActor
@Test func fromAllowedAnAPIForbiddenIsNotAllowed() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  api.enqueue(
    .status(403, contentType: "application/problem+json", body: #"{"status":403}"#))
  let check = makeCheck(api, name: "Test")

  await check.run()
  await check.run()

  #expect(check.state == .notAllowed)
}

@MainActor
@Test func twoChecksAtTheSameTimeSendOneRequest() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let hold = api.holdNext()
  let check = makeCheck(api, name: "Test")

  let first = Task { await check.run() }
  let second = Task { await check.run() }
  await hold.waitUntilEntered(1)
  for _ in 0..<200 {
    await Task.yield()
  }
  hold.release()
  await first.value
  await second.value

  #expect(api.calls.count == 1)
  #expect(check.state == .allowed(name: "Test"))
}

@MainActor
private func makeCheck(_ api: FakeAPI, name: String? = nil) -> AccessCheck {
  AccessCheck(client: makeClient(api), userName: { name })
}
