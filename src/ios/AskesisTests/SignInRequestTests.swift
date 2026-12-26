import Foundation
import Testing

@testable import Askesis

@Test func authorizationPageHasExactlyTheEightContractParameters() {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"
  )

  let items =
    URLComponents(url: request.authorizationURL, resolvingAgainstBaseURL: false)?
    .queryItems ?? []
  let names = items.map(\.name)

  #expect(request.authorizationURL.scheme == "http")
  #expect(request.authorizationURL.host == "localhost")
  #expect(request.authorizationURL.port == 1411)
  #expect(request.authorizationURL.path == "/authorize")
  #expect(
    names == [
      "response_type",
      "client_id",
      "redirect_uri",
      "scope",
      "resource",
      "state",
      "code_challenge",
      "code_challenge_method",
    ])
  #expect(value("response_type", in: items) == "code")
  #expect(value("client_id", in: items) == "askesis-ios")
  #expect(value("redirect_uri", in: items) == "askesis://sign-in")
  #expect(value("scope", in: items) == "openid profile offline_access")
  #expect(value("resource", in: items) == "https://api.askesis.test")
  #expect(value("state", in: items) == "state-value")
  #expect(value("code_challenge_method", in: items) == "S256")
}

@Test func rfc7636ExampleGivesItsExpectedChallenge() {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"
  )

  #expect(request.codeChallenge == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM")
  let items =
    URLComponents(url: request.authorizationURL, resolvingAgainstBaseURL: false)?
    .queryItems ?? []
  #expect(value("code_challenge", in: items) == "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM")
}

@Test func twoAttemptsHaveDifferentStateAndVerifier() {
  let first = SignInRequest(server: .local)
  let second = SignInRequest(server: .local)

  #expect(first.state != second.state)
  #expect(first.codeVerifier != second.codeVerifier)
  #expect(first.state.count == 43)
  #expect(first.codeVerifier.count == 43)
}

@Test(
  arguments: [
    "askesis://sign-in?code=abc&state=other-state",
    "askesis://sign-in?code=abc",
    "askesis://sign-in?state=state-value",
    "askesis://sign-in?code=&state=state-value",
    "askesis://sign-in?error=access_denied&state=state-value",
    "askesis://sign-in",
  ]
)
func rejectedCallbackAnswersHaveNoCode(callback: String) {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "verifier"
  )

  #expect(request.authorizationCode(from: URL(string: callback)!) == nil)
}

@Test func matchingStateAndCodeAreAccepted() {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "verifier"
  )

  #expect(
    request.authorizationCode(
      from: URL(string: "askesis://sign-in?code=abc&state=state-value")!)
      == "abc")
}

@Test func exchangeSendsTheVerifier() {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "the-verifier"
  )
  let tokenRequest = request.tokenRequest(code: "the-code")
  let body = String(data: tokenRequest.httpBody ?? Data(), encoding: .utf8) ?? ""
  let fields = formFields(body)

  #expect(tokenRequest.httpMethod == "POST")
  #expect(tokenRequest.url?.path == "/api/oidc/token")
  #expect(
    tokenRequest.value(forHTTPHeaderField: "Content-Type")
      == "application/x-www-form-urlencoded")
  #expect(fields["grant_type"] == "authorization_code")
  #expect(fields["client_id"] == "askesis-ios")
  #expect(fields["redirect_uri"] == "askesis://sign-in")
  #expect(fields["code"] == "the-code")
  #expect(fields["code_verifier"] == "the-verifier")
}

@Test func codeWithPlusAndAmpersandArrivesUnchanged() {
  let request = SignInRequest(
    server: .local,
    state: "state-value",
    codeVerifier: "the-verifier"
  )
  let code = "a+b&c"
  let tokenRequest = request.tokenRequest(code: code)
  let body = String(data: tokenRequest.httpBody ?? Data(), encoding: .utf8) ?? ""

  #expect(body.contains("%2B"))
  #expect(body.contains("%26"))
  #expect(formFields(body)["code"] == code)
}

private func value(_ name: String, in items: [URLQueryItem]) -> String? {
  items.first { $0.name == name }?.value
}

private func formFields(_ body: String) -> [String: String] {
  var fields: [String: String] = [:]
  for pair in body.split(separator: "&") {
    let parts = pair.split(separator: "=", maxSplits: 1).map(String.init)
    guard parts.count == 2 else { continue }
    let name = parts[0].removingPercentEncoding ?? parts[0]
    let value =
      parts[1]
      .replacingOccurrences(of: "+", with: " ")
      .removingPercentEncoding ?? parts[1]
    fields[name] = value
  }
  return fields
}
