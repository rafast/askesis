import Foundation
import OpenAPIRuntime

/// Reads ISO-8601 dates with or without a fraction of a second.
///
/// .NET writes the fraction only when there is one, with up to 7 digits. Apple's
/// `iso8601` transcoder rejects a fraction, and `iso8601WithFractionalSeconds`
/// rejects a date that has none.
struct OptionalISO8601DateTranscoder: DateTranscoder {
  func decode(_ value: String) throws -> Date {
    if let date = formatter(fractionalSeconds: true).date(from: value) {
      return date
    }
    if let date = formatter(fractionalSeconds: false).date(from: value) {
      return date
    }
    throw DecodingError.dataCorrupted(
      .init(codingPath: [], debugDescription: "Expected date string to be ISO8601-formatted."))
  }

  func encode(_ date: Date) throws -> String {
    let fractional = formatter(fractionalSeconds: true).string(from: date)
    if fractional.contains(".") {
      return fractional
    }
    return formatter(fractionalSeconds: false).string(from: date)
  }

  private func formatter(fractionalSeconds: Bool) -> ISO8601DateFormatter {
    let formatter = ISO8601DateFormatter()
    formatter.formatOptions =
      fractionalSeconds
      ? [.withInternetDateTime, .withFractionalSeconds]
      : [.withInternetDateTime]
    return formatter
  }
}
