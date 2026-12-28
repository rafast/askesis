import Foundation

/// Limits `x` to 0...1 and returns `x² (3 - 2x)`.
func smooth(_ x: Double) -> Double {
  let t = min(1, max(0, x))
  return t * t * (3 - 2 * t)
}

/// One closed growth ring. Distances are parts of the symbol: 0 is its
/// center and 1 is its edge. Later cards move `radius`.
struct GrowthRing: Equatable, Sendable {
  var index: Int
  var radius: Double
  var lineWidth: Double
  var startAngle: Double
  var a: Double
  var pa: Double
  var b: Double
  var pb: Double

  static let drawingTime: TimeInterval = 2
  static let pointCount = 180

  /// The six rings of the sign-in symbol, evenly spaced.
  static let even: [GrowthRing] = [
    GrowthRing(
      index: 0, radius: 0.15, lineWidth: 1.6, startAngle: 0.6, a: 0.020, pa: 1.1, b: 0.010,
      pb: 0.4),
    GrowthRing(
      index: 1, radius: 0.30, lineWidth: 1.2, startAngle: 2.9, a: 0.016, pa: 3.0, b: 0.009,
      pb: 2.2),
    GrowthRing(
      index: 2, radius: 0.45, lineWidth: 1.7, startAngle: 5.0, a: 0.014, pa: 5.2, b: 0.008,
      pb: 4.1),
    GrowthRing(
      index: 3, radius: 0.60, lineWidth: 1.3, startAngle: 1.7, a: 0.012, pa: 0.3, b: 0.008,
      pb: 5.6),
    GrowthRing(
      index: 4, radius: 0.75, lineWidth: 1.5, startAngle: 3.8, a: 0.011, pa: 2.4, b: 0.007,
      pb: 1.3),
    GrowthRing(
      index: 5, radius: 0.90, lineWidth: 1.9, startAngle: 5.9, a: 0.010, pa: 4.4, b: 0.006,
      pb: 3.2),
  ]

  /// The part of the ring already drawn at `time` seconds.
  func drawnFraction(at time: TimeInterval) -> Double {
    smooth((time - 0.25 * Double(index)) / 0.75)
  }

  /// Angle of point `index` on the ring, in radians.
  func angle(of index: Int) -> Double {
    startAngle + 2 * Double.pi * Double(index) / Double(Self.pointCount)
  }

  /// The 180 points of the ring, in symbol space.
  var points: [(x: Double, y: Double)] {
    (0..<Self.pointCount).map { point(at: $0) }
  }

  func point(at index: Int) -> (x: Double, y: Double) {
    let theta = angle(of: index)
    let shared =
      0.030 * sin(2 * theta + 0.6) + 0.018 * sin(3 * theta + 2.1) + 0.007 * sin(5 * theta + 4.0)
    let detail = a * sin(4 * theta + pa) + b * sin(7 * theta + pb)
    let distance = radius * (1 + shared) + detail * 0.45 * min(1, 0.25 + radius)
    let x = distance * cos(theta) - 0.075 * (1 - radius)
    let y = distance * sin(theta) + 0.060 * (1 - radius)
    return (x, y)
  }
}
