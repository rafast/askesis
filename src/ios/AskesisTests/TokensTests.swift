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
