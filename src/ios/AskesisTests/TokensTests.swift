import Foundation
import Testing

@testable import Askesis

@Test func pocketIDAnswerSetsExpiresAtExactly3600SecondsAfterArrival() {
  let receivedAt = Date(timeIntervalSince1970: 1_800_000_000)
  let data = Data(
    #"{"access_token":"access","refresh_token":"refresh","id_token":"id","expires_in":3600}"#
      .utf8)

  let tokens = Tokens(json: data, receivedAt: receivedAt)

  #expect(
    tokens
      == Tokens(
        accessToken: "access",
        refreshToken: "refresh",
        idToken: "id",
        expiresAt: receivedAt.addingTimeInterval(3600)
      ))
}

@Test func answerWithoutExpiresInIsNotValid() {
  let data = Data(
    #"{"access_token":"access","refresh_token":"refresh","id_token":"id"}"#.utf8)

  #expect(Tokens(json: data, receivedAt: Date(timeIntervalSince1970: 0)) == nil)
}

@Test func givenNameIsTheUserName() {
  #expect(tokens(idToken: idToken(#"{"given_name":"Test"}"#)).userName == "Test")
}

@Test func nameIsUsedWhenGivenNameIsMissing() {
  #expect(tokens(idToken: idToken(#"{"name":"Test"}"#)).userName == "Test")
}

@Test func nameIsUsedWhenGivenNameIsEmpty() {
  #expect(
    tokens(idToken: idToken(#"{"given_name":"","name":"Test"}"#)).userName == "Test")
}

@Test func base64URLPayloadWithHyphenAndUnderscoreIsRead() {
  let payload = #"{"given_name":">>>???"}"#
  let encoded = base64URL(payload)
  #expect(encoded.contains("-"))
  #expect(encoded.contains("_"))
  #expect(tokens(idToken: "header.\(encoded).sig").userName == ">>>???")
}

@Test(
  arguments: [
    "id",
    "header.@@@.sig",
    "header.\(base64URL("not-json")).sig",
    "header.\(base64URL(#"{"sub":"1"}"#)).sig",
    "header.\(base64URL(#"{"given_name":"","name":""}"#)).sig",
  ]
)
func unreadableIDTokensGiveNoName(idToken: String) {
  #expect(tokens(idToken: idToken).userName == nil)
}

private func tokens(idToken: String) -> Tokens {
  Tokens(
    accessToken: "access",
    refreshToken: "refresh",
    idToken: idToken,
    expiresAt: Date(timeIntervalSince1970: 1_800_003_600)
  )
}

private func idToken(_ payload: String) -> String {
  "header.\(base64URL(payload)).sig"
}

private func base64URL(_ payload: String) -> String {
  Data(payload.utf8).base64EncodedString()
    .replacingOccurrences(of: "+", with: "-")
    .replacingOccurrences(of: "/", with: "_")
    .replacingOccurrences(of: "=", with: "")
}
