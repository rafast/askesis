import Foundation

/// The gold light of the symbol, `time` seconds after the rings are ready.
struct Breath: Equatable, Sendable {
  var air: Double
  var strength: Double
  var swell: Double

  static let cycle: TimeInterval = 14

  /// Reduce Motion: a still light that covers a little more than half the rings.
  static let still = Breath(air: 0.6, strength: 1, swell: 0)

  init(air: Double, strength: Double, swell: Double) {
    self.air = air
    self.strength = strength
    self.swell = swell
  }

  init(at time: TimeInterval) {
    let cycleTime = time.truncatingRemainder(dividingBy: Self.cycle)
    let t = cycleTime < 0 ? cycleTime + Self.cycle : cycleTime
    strength = smooth(time / 1.2)
    if t < 4 {
      air = smooth(t / 4)
      swell = 0
    } else if t < 6 {
      air = 1
      swell = Self.swell(part: (t - 4) / 2)
    } else if t < 12 {
      air = 1 - smooth((t - 6) / 6)
      swell = 0
    } else {
      air = 0
      swell = Self.swell(part: (t - 12) / 2)
    }
  }

  var front: Double {
    0.16 + 0.80 * air + 0.05 * swell
  }

  var glow: Double {
    0.42 * strength * (0.25 + 0.75 * air) * (1 + 0.5 * swell)
  }

  /// Opacity of the light at distance `d` from the center of the symbol.
  func light(_ d: Double) -> Double {
    let falloff = 0.30 + 0.45 * air
    let value =
      strength * smooth((front + 0.20 - d) / 0.42)
      * (0.40 + 0.60 * exp(-pow(d / falloff, 2)))
      * (1 - 0.18 * air + 0.14 * swell)
    return min(1, value)
  }

  /// How much the edge of the light thickens a line at distance `d`.
  func edge(_ d: Double) -> Double {
    let width = d > front ? 0.15 : 0.30
    return strength * exp(-pow((d - front) / width, 2)) * (1 - 0.45 * air)
  }

  private static func swell(part: Double) -> Double {
    let wave = sin(.pi * part)
    return wave * wave * 2 / 3
  }
}
