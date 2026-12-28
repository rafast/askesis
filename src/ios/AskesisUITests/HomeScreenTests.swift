import UIKit
import XCTest

final class HomeScreenTests: XCTestCase {
  override func setUp() {
    continueAfterFailure = false
  }

  @MainActor
  func testSignInInDarkModePersistsUntilSignOutAndPassesTheAccessibilityAudit() throws {
    try signInPersistsUntilSignOutAndPassesTheAccessibilityAudit(appearance: "dark")
  }

  @MainActor
  func testSignInInLightModePersistsUntilSignOutAndPassesTheAccessibilityAudit() throws {
    try signInPersistsUntilSignOutAndPassesTheAccessibilityAudit(appearance: "light")
  }

  @MainActor
  func testSignInScreenMovesWhenMovementIsOn() throws {
    let server = try FakeServer()
    try server.start()
    defer { server.stop() }

    let app = XCUIApplication()
    app.launchEnvironment["ASKESIS_ISSUER"] = server.issuer.absoluteString
    app.launchEnvironment["ASKESIS_API"] = server.issuer.absoluteString
    app.launchEnvironment["ASKESIS_APPEARANCE"] = "dark"
    app.launchArguments = ["-UIPreferredContentSizeCategoryName", "UICTContentSizeCategoryL"]
    app.launch()

    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
    let opened = Date()
    wait(until: opened.addingTimeInterval(3))
    let first = screenshotWithoutStatusBar(in: app)
    wait(until: opened.addingTimeInterval(5))
    let second = screenshotWithoutStatusBar(in: app)
    XCTAssertNotEqual(first, second, "The sign-in screen did not move.")
  }

  @MainActor
  private func signInPersistsUntilSignOutAndPassesTheAccessibilityAudit(appearance: String) throws {
    let server = try FakeServer()
    try server.start()
    defer { server.stop() }

    let app = XCUIApplication()
    app.launchEnvironment["ASKESIS_ISSUER"] = server.issuer.absoluteString
    app.launchEnvironment["ASKESIS_API"] = server.issuer.absoluteString
    app.launchEnvironment["ASKESIS_APPEARANCE"] = appearance
    app.launchEnvironment["ASKESIS_MOVEMENT"] = "off"
    app.launchArguments = ["-UIPreferredContentSizeCategoryName", "UICTContentSizeCategoryL"]
    app.launch()

    XCTAssertTrue(app.buttons["Sign in"].waitForExistence(timeout: 60))
    assertBackgroundMatches(appearance, in: app)
    assertSignInScreenIsStill(in: app)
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

  /// The left edge, halfway down, is background. Light and dark are told
  /// apart by luminance, because the screenshot may use another color space.
  @MainActor
  private func assertBackgroundMatches(_ appearance: String, in app: XCUIApplication) {
    let luminance = backgroundLuminance(in: app)
    if appearance == "dark" {
      XCTAssertLessThan(luminance, 0.5, "The background is not dark.")
    } else {
      XCTAssertGreaterThan(luminance, 0.5, "The background is not light.")
    }
  }

  @MainActor
  private func assertSignInScreenIsStill(in app: XCUIApplication) {
    let first = screenshotWithoutStatusBar(in: app)
    Thread.sleep(forTimeInterval: 1)
    let second = screenshotWithoutStatusBar(in: app)
    XCTAssertEqual(first, second, "The sign-in screen moved.")
  }

  @MainActor
  private func screenshotWithoutStatusBar(in app: XCUIApplication) -> Data {
    let image = app.screenshot().image
    guard let cgImage = image.cgImage else {
      XCTFail("The screenshot has no image.")
      return Data()
    }
    let scale = image.scale
    // The status bar is not in the app's accessibility tree. Crop a strip
    // tall enough for the Dynamic Island bar on this simulator.
    let statusBarHeight = min(62 * scale, CGFloat(cgImage.height) / 4)
    let crop = CGRect(
      x: 0,
      y: statusBarHeight,
      width: CGFloat(cgImage.width),
      height: CGFloat(cgImage.height) - statusBarHeight
    )
    guard let cropped = cgImage.cropping(to: crop) else {
      XCTFail("The screenshot could not be cropped.")
      return Data()
    }
    return UIImage(cgImage: cropped, scale: scale, orientation: image.imageOrientation)
      .pngData() ?? Data()
  }

  private func wait(until date: Date) {
    let remaining = date.timeIntervalSinceNow
    if remaining > 0 {
      Thread.sleep(forTimeInterval: remaining)
    }
  }

  @MainActor
  private func backgroundLuminance(in app: XCUIApplication) -> CGFloat {
    let image = app.screenshot().image
    guard let cgImage = image.cgImage else {
      XCTFail("The screenshot has no image.")
      return 0
    }
    let x = 0
    let y = cgImage.height / 2
    guard let pixel = cgImage.cropping(to: CGRect(x: x, y: y, width: 1, height: 1)) else {
      XCTFail("The screenshot has no pixel at the left edge.")
      return 0
    }
    var bytes = [UInt8](repeating: 0, count: 4)
    let drawn = bytes.withUnsafeMutableBytes { buffer -> Bool in
      guard
        let context = CGContext(
          data: buffer.baseAddress,
          width: 1,
          height: 1,
          bitsPerComponent: 8,
          bytesPerRow: 4,
          space: CGColorSpace(name: CGColorSpace.sRGB)!,
          bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
        )
      else {
        return false
      }
      context.draw(pixel, in: CGRect(x: 0, y: 0, width: 1, height: 1))
      return true
    }
    XCTAssertTrue(drawn, "The background pixel could not be read.")
    let red = linearized(CGFloat(bytes[0]) / 255)
    let green = linearized(CGFloat(bytes[1]) / 255)
    let blue = linearized(CGFloat(bytes[2]) / 255)
    return 0.2126 * red + 0.7152 * green + 0.0722 * blue
  }

  private func linearized(_ channel: CGFloat) -> CGFloat {
    if channel <= 0.04045 {
      return channel / 12.92
    }
    return pow((channel + 0.055) / 1.055, 2.4)
  }
}
