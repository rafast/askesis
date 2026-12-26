import XCTest

final class HomeScreenTests: XCTestCase {
  @MainActor
  func testSignInPersistsUntilSignOutAndPassesTheAccessibilityAudit() throws {
    let pocketID = try FakePocketID()
    try pocketID.start()
    defer { pocketID.stop() }

    let app = XCUIApplication()
    app.launchEnvironment["ASKESIS_ISSUER"] = pocketID.issuer.absoluteString
    app.launchArguments = ["-UIPreferredContentSizeCategoryName", "UICTContentSizeCategoryL"]
    app.launch()

    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.buttons["Sign in"].tap()
    XCTAssertTrue(
      app.staticTexts["Sign-in failed. Try again."].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.buttons["Sign in"].tap()
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 60))
    try app.performAccessibilityAudit()

    app.terminate()
    app.launch()
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 60))

    app.buttons["Sign out"].tap()
    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))

    app.terminate()
    app.launch()
    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
  }
}
