import XCTest

final class HomeScreenTests: XCTestCase {
  override func setUp() {
    continueAfterFailure = false
  }

  @MainActor
  func testSignInPersistsUntilSignOutAndPassesTheAccessibilityAudit() throws {
    let server = try FakeServer()
    try server.start()
    defer { server.stop() }

    let app = XCUIApplication()
    app.launchEnvironment["ASKESIS_ISSUER"] = server.issuer.absoluteString
    app.launchEnvironment["ASKESIS_API"] = server.issuer.absoluteString
    app.launchArguments = ["-UIPreferredContentSizeCategoryName", "UICTContentSizeCategoryL"]
    app.launch()

    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.buttons["Sign in"].tap()
    XCTAssertTrue(
      app.staticTexts["Sign-in failed. Try again."].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    server.answerMe(
      status: 403,
      contentType: "application/problem+json",
      body: #"{"status":403}"#
    )
    app.buttons["Sign in"].tap()
    XCTAssertTrue(app.staticTexts["No access"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.buttons["Sign out"].tap()
    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))

    server.answerMe(status: 502, contentType: "text/plain", body: "bad gateway")
    app.buttons["Sign in"].tap()
    XCTAssertTrue(app.staticTexts["Askesis did not answer"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    server.answerMe(
      status: 200,
      contentType: "application/json",
      body: #"{"timeZone":"America/Sao_Paulo"}"#
    )
    app.buttons["Try again"].tap()
    XCTAssertTrue(app.staticTexts["Hello, Test."].waitForExistence(timeout: 60))
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.terminate()
    app.launch()
    XCTAssertTrue(app.staticTexts["Hello, Test."].waitForExistence(timeout: 60))
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 60))

    app.buttons["Sign out"].tap()
    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))

    app.terminate()
    app.launch()
    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
  }
}
