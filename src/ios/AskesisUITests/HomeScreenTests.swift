import XCTest

final class HomeScreenTests: XCTestCase {
  @MainActor
  func testHomeShowsNutritionComingSoonAndPassesTheAccessibilityAudit() throws {
    let app = XCUIApplication()
    app.launch()
    XCTAssertTrue(app.staticTexts["Nutrition, Coming Soon"].waitForExistence(timeout: 10))
    try app.performAccessibilityAudit()
  }
}
