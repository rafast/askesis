import Foundation

/// Tokens kept after a successful sign-in. `Codable` is only for the Keychain.
struct Tokens: Equatable, Sendable, Codable {
  var accessToken: String
  var refreshToken: String
  var idToken: String
  var expiresAt: Date

  init(accessToken: String, refreshToken: String, idToken: String, expiresAt: Date) {
    self.accessToken = accessToken
    self.refreshToken = refreshToken
    self.idToken = idToken
    self.expiresAt = expiresAt
  }

  /// Reads the Pocket ID token answer. An answer without `expires_in` is not valid.
  init?(json data: Data, receivedAt: Date) {
    struct Payload: Decodable {
      var accessToken: String
      var refreshToken: String
      var idToken: String
      var expiresIn: Double

      enum CodingKeys: String, CodingKey {
        case accessToken = "access_token"
        case refreshToken = "refresh_token"
        case idToken = "id_token"
        case expiresIn = "expires_in"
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
      idToken: payload.idToken,
      expiresAt: receivedAt.addingTimeInterval(payload.expiresIn)
    )
  }
}
