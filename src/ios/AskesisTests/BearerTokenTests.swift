import Foundation
import HTTPTypes
import OpenAPIRuntime
import OpenAPIURLSession
import Synchronization
import Testing

@testable import Askesis

@Test func everyRequestCarriesTheAccessToken() async throws {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let client = makeClient(
    api,
    token: BearerToken { refused in
      #expect(refused == nil)
      return "access"
    }
  )

  _ = try await client.getMe()

  #expect(api.calls.map(\.authorization) == ["Bearer access"])
}

@Test func withoutATokenNothingIsSent() async {
  let api = FakeAPI()
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let client = makeClient(
    api,
    token: BearerToken { _ in
      throw TokenKeeper.Failure.signedOut
    }
  )

  do {
    _ = try await client.getMe()
    Issue.record("expected the call to fail without a token")
  } catch let error as ClientError {
    #expect(error.underlyingError as? TokenKeeper.Failure == .signedOut)
  } catch {
    Issue.record("expected ClientError wrapping signedOut")
  }
  #expect(api.calls.isEmpty)
}

@Test func unauthorizedRenewsAndRepeatsOnceWithTheNewToken() async throws {
  let api = FakeAPI()
  api.enqueue(.status(401, contentType: "application/problem+json", body: "{}"))
  api.enqueue(.json(#"{"timeZone":"America/Sao_Paulo"}"#))
  let asked = Mutex<[String?]>([])
  let client = makeClient(
    api,
    token: BearerToken { refused in
      asked.withLock { $0.append(refused) }
      return refused == nil ? "old" : "new"
    }
  )

  let me = try await client.getMe().ok.body.json

  #expect(me.timeZone == "America/Sao_Paulo")
  #expect(asked.withLock { $0 } == [nil, "old"])
  #expect(api.calls.map(\.authorization) == ["Bearer old", "Bearer new"])
}

@Test func aSecondUnauthorizedIsTheAnswerWithTwoRequests() async throws {
  let api = FakeAPI()
  api.enqueue(.status(401, contentType: "application/problem+json", body: "{}"))
  api.enqueue(.status(401, contentType: "application/problem+json", body: "{}"))
  let client = makeClient(
    api,
    token: BearerToken { refused in
      refused == nil ? "old" : "new"
    }
  )

  let output = try await client.getMe()

  guard case .undocumented(let status, _) = output else {
    Issue.record("expected the second 401")
    return
  }
  #expect(status == 401)
  #expect(api.calls.count == 2)
}

@Test(
  arguments: [403, 500, 502]
)
func otherFailuresAreNotRepeated(status: Int) async throws {
  let api = FakeAPI()
  api.enqueue(.status(status, contentType: "application/problem+json", body: "{}"))
  let client = makeClient(
    api,
    token: BearerToken { refused in
      #expect(refused == nil)
      return "access"
    }
  )

  let output = try await client.getMe()

  guard case .undocumented(let code, _) = output else {
    Issue.record("expected status \(status)")
    return
  }
  #expect(code == status)
  #expect(api.calls.count == 1)
}

@Test func aBodyThatCanBeReadOnlyOnceIsNotRepeated() async throws {
  let api = FakeAPI()
  api.enqueue(.status(401, contentType: "application/problem+json", body: "{}"))
  let client = makeClient(
    api,
    token: BearerToken { refused in
      #expect(refused == nil)
      return "access"
    }
  )
  let body = HTTPBody(
    AsyncStream<HTTPBody.ByteChunk> { continuation in
      continuation.finish()
    },
    length: .known(0),
    iterationBehavior: .single
  )

  let (_, responseBody) = try await api.sendThrough(
    client: client,
    body: body
  )
  _ = responseBody

  #expect(api.calls.count == 1)
}

@Test func transportHasNoDiskCacheAndAFifteenSecondTimeout() {
  let session = URLSessionTransport.withoutCache.configuration.session
  #expect(session.configuration.urlCache == nil)
  #expect(session.configuration.timeoutIntervalForRequest == 15)
  #expect(session !== URLSession.shared)
}

extension FakeAPI {
  /// Sends a request with a body through `BearerToken`, because `getMe` has none.
  fileprivate func sendThrough(
    client: Client,
    body: HTTPBody
  ) async throws -> (HTTPResponse, HTTPBody?) {
    _ = client
    let token = BearerToken { refused in
      #expect(refused == nil)
      return "access"
    }
    return try await token.intercept(
      HTTPRequest(method: .post, scheme: "http", authority: "localhost", path: "/api/me"),
      body: body,
      baseURL: URL(string: "http://localhost")!,
      operationID: "GetMe",
      next: { request, body, baseURL in
        try await self.send(
          request, body: body, baseURL: baseURL, operationID: "GetMe")
      }
    )
  }
}
