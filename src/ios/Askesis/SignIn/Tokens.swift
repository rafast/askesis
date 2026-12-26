import Foundation

/// Tokens kept in memory after a successful sign-in.
struct Tokens: Equatable, Sendable {
  var accessToken: String
  var refreshToken: String
  var idToken: String

  init(accessToken: String, refreshToken: String, idToken: String) {
    self.accessToken = accessToken
    self.refreshToken = refreshToken
    self.idToken = idToken
  }

  init?(json data: Data) {
    struct Payload: Decodable {
      var accessToken: String
      var refreshToken: String
      var idToken: String

      enum CodingKeys: String, CodingKey {
        case accessToken = "access_token"
        case refreshToken = "refresh_token"
        case idToken = "id_token"
      }
    }
    guard let payload = try? JSONDecoder().decode(Payload.self, from: data),
      !payload.accessToken.isEmpty,
      !payload.refreshToken.isEmpty,
      !payload.idToken.isEmpty
    else {
      return nil
    }
    self.init(
      accessToken: payload.accessToken,
      refreshToken: payload.refreshToken,
      idToken: payload.idToken
    )
  }
}
