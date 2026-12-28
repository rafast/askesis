import Foundation
import Testing

@testable import Askesis

@Test func thereAreSixEvenRings() {
  #expect(GrowthRing.even.count == 6)
  #expect(GrowthRing.even.map(\.index) == [0, 1, 2, 3, 4, 5])
  #expect(GrowthRing.even.map(\.radius) == [0.15, 0.30, 0.45, 0.60, 0.75, 0.90])
}

@Test func eachRingHas180ClosedPoints() {
  for ring in GrowthRing.even {
    #expect(ring.points.count == 180)
    let first = ring.point(at: 0)
    let closed = ring.pointAfterAFullTurn()
    #expect(hypot(first.x - closed.x, first.y - closed.y) < 1e-12)
  }
}

@Test func neighboringRingsStayMoreThanEightHundredthsApart() {
  for index in 0..<5 {
    let distance = nearestDistance(GrowthRing.even[index], GrowthRing.even[index + 1])
    #expect(distance > 0.08)
  }
}

@Test func everyPointIsInsideTheSymbol() {
  for ring in GrowthRing.even {
    for point in ring.points {
      #expect(hypot(point.x, point.y) <= 1)
    }
  }
}

@Test func ringsAreDrawnFromTheCenterOutAndEndAtTwoSeconds() {
  #expect(GrowthRing.drawingTime == 2)
  #expect(GrowthRing.even[0].drawnFraction(at: 0) == 0)
  #expect(GrowthRing.even[0].drawnFraction(at: 0.25) > 0)
  #expect(GrowthRing.even[1].drawnFraction(at: 0.25) == 0)
  #expect(GrowthRing.even[1].drawnFraction(at: 0.5) > 0)
  #expect(GrowthRing.even[2].drawnFraction(at: 0.5) == 0)
  for ring in GrowthRing.even {
    #expect(ring.drawnFraction(at: 2) == 1)
    if ring.index > 0 {
      #expect(
        ring.drawnFraction(at: 1) <= GrowthRing.even[ring.index - 1].drawnFraction(at: 1))
    }
  }
}

private func nearestDistance(_ first: GrowthRing, _ second: GrowthRing) -> Double {
  var nearest = Double.infinity
  for point in first.points {
    for other in second.points {
      nearest = min(nearest, hypot(point.x - other.x, point.y - other.y))
    }
  }
  return nearest
}

extension GrowthRing {
  fileprivate func pointAfterAFullTurn() -> (x: Double, y: Double) {
    let theta = startAngle + 2 * Double.pi
    let shared =
      0.030 * sin(2 * theta + 0.6) + 0.018 * sin(3 * theta + 2.1) + 0.007 * sin(5 * theta + 4.0)
    let detail = a * sin(4 * theta + pa) + b * sin(7 * theta + pb)
    let distance = radius * (1 + shared) + detail * 0.45 * min(1, 0.25 + radius)
    let x = distance * cos(theta) - 0.075 * (1 - radius)
    let y = distance * sin(theta) + 0.060 * (1 - radius)
    return (x, y)
  }
}
