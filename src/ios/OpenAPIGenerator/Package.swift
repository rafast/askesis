// swift-tools-version: 6.2
import PackageDescription

let package = Package(
  name: "OpenAPIGenerator",
  platforms: [
    .macOS(.v15)
  ],
  dependencies: [
    .package(url: "https://github.com/apple/swift-openapi-generator", exact: "1.14.4")
  ]
)
