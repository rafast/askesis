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
    "2026-03-01T10:00:00Z",
    "2026-03-01T10:00:00.1Z",
    "2026-03-01T10:00:00.123456Z",
    "2026-03-01T10:00:00.1234567Z",
  ]
)
func checkInReadsUpdatedAtFractionsAndMildSoreness(updatedAt: String) async throws {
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
  #expect(checkIn.updatedAt == (try OptionalISO8601DateTranscoder().decode(updatedAt)))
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
