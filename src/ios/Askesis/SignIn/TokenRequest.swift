import Foundation

extension Server {
  /// Builds the token-endpoint form. Field order is kept, and `+` is encoded.
  func tokenRequest(_ fields: [(String, String)]) -> URLRequest {
    var request = URLRequest(url: tokenURL)
    request.httpMethod = "POST"
    request.setValue(
      "application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
    let body = fields.map { "\($0.0)=\(Self.formEncode($0.1))" }.joined(separator: "&")
    request.httpBody = Data(body.utf8)
    return request
  }

  private var tokenURL: URL {
    var components = URLComponents()
    components.scheme = issuer.scheme
    components.host = issuer.host
    components.port = issuer.port
    components.path = "/api/oidc/token"
    return components.url!
  }

  /// Encodes a form value. `+` becomes `%2B`, because a raw `+` is a space.
  static func formEncode(_ value: String) -> String {
    var allowed = CharacterSet.alphanumerics
    allowed.insert(charactersIn: "-._~")
    return value.addingPercentEncoding(withAllowedCharacters: allowed) ?? ""
  }
}
