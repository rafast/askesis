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

  /// `given_name` of the ID token, or `name` when that is missing or empty.
  /// The signature is not checked: the token came straight from Pocket ID.
  var userName: String? {
    let parts = idToken.split(separator: ".", omittingEmptySubsequences: false)
    guard parts.count >= 2, let payload = Data(base64URL: String(parts[1])) else {
      return nil
    }
    struct Claims: Decodable {
      var givenName: String?
      var name: String?

      enum CodingKeys: String, CodingKey {
        case givenName = "given_name"
        case name
      }
    }
    guard let claims = try? JSONDecoder().decode(Claims.self, from: payload) else {
      return nil
    }
    if let givenName = claims.givenName, !givenName.isEmpty {
      return givenName
    }
    if let name = claims.name, !name.isEmpty {
      return name
    }
    return nil
  }
}

extension Data {
  /// Decodes base64url without padding.
  fileprivate init?(base64URL: String) {
    var base64 =
      base64URL
      .replacingOccurrences(of: "-", with: "+")
      .replacingOccurrences(of: "_", with: "/")
    let remainder = base64.count % 4
    if remainder > 0 {
      base64.append(String(repeating: "=", count: 4 - remainder))
    }
    self.init(base64Encoded: base64)
  }
}
