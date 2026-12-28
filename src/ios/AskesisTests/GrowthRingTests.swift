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
    let closed = ring.point(at: GrowthRing.pointCount)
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
