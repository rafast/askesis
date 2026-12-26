import Foundation
import HTTPTypes
import OpenAPIRuntime
import Testing

@testable import Askesis

@Test func getMeReadsTheTimeZoneThroughTheGeneratedClient() async throws {
  let client = Client(
    server: URL(string: "http://localhost")!,
    transport: FakeTransport(json: #"{"timeZone":"America/Sao_Paulo"}"#)
  )

  let me = try await client.getMe().ok.body.json

  #expect(me.timeZone == "America/Sao_Paulo")
}

@Test(
  arguments: [
    ("2026-03-01T10:00:00Z", 0.0),
    ("2026-03-01T10:00:00.1Z", 0.1),
    ("2026-03-01T10:00:00.123456Z", 0.123456),
    ("2026-03-01T10:00:00.1234567Z", 0.1234567),
  ]
)
func checkInReadsUpdatedAtFractionsAndMildSoreness(
  updatedAt: String, fraction: Double
) async throws {
  let json = """
    {
      "day": "2026-03-01",
      "answers": {
        "sleepQuality": 4,
        "energy": 3,
        "mood": 5,
        "soreness": "mild",
        "sorenessAreas": ["calves"],
        "pain": "none",
        "painAreas": [],
        "symptoms": []
      },
      "updatedAt": "\(updatedAt)"
    }
    """
  let client = Client(
    server: URL(string: "http://localhost")!,
    transport: FakeTransport(json: json)
  )

  let checkIn = try await client.getCheckIn(path: .init(day: "2026-03-01")).ok.body.json

  #expect(checkIn.answers.soreness == .mild)
  let expected = Date(timeIntervalSince1970: 1_772_359_200 + fraction)
  #expect(abs(checkIn.updatedAt.timeIntervalSince(expected)) < 0.001)
}

private struct FakeTransport: ClientTransport {
  var json: String

  func send(
    _ request: HTTPRequest,
    body: HTTPBody?,
    baseURL: URL,
    operationID: String
  ) async throws -> (HTTPResponse, HTTPBody?) {
    var response = HTTPResponse(status: .ok)
    response.headerFields[.contentType] = "application/json"
    return (response, HTTPBody(json))
  }
}
