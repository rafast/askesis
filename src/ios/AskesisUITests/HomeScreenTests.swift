import XCTest

final class HomeScreenTests: XCTestCase {
  @MainActor
  func testSignInFailureThenHomeAndPassesTheAccessibilityAudit() throws {
    let pocketID = try FakePocketID()
    try pocketID.start()
    defer { pocketID.stop() }

    let app = XCUIApplication()
    app.launchEnvironment["ASKESIS_ISSUER"] = pocketID.issuer.absoluteString
    app.launch()

    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 10))
    try app.performAccessibilityAudit()

    app.buttons["Sign in"].tap()
    confirmSignInSheetIfNeeded()
    XCTAssertTrue(
      app.staticTexts["Sign-in failed. Try again."].waitForExistence(timeout: 15))
    try app.performAccessibilityAudit()

    app.buttons["Sign in"].tap()
    confirmSignInSheetIfNeeded()
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 15))
    try app.performAccessibilityAudit()
  }

  @MainActor
  private func confirmSignInSheetIfNeeded() {
    let app = XCUIApplication()
    let continueButton = app.buttons["Continue"]
    if continueButton.waitForExistence(timeout: 3) {
      continueButton.tap()
      return
    }
    let springboard = XCUIApplication(bundleIdentifier: "com.apple.springboard")
    let springboardContinue = springboard.buttons["Continue"]
    if springboardContinue.waitForExistence(timeout: 2) {
      springboardContinue.tap()
    }
  }
}
