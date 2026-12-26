import MatchStatistics.Interval
import MatchStatistics.Difference
import MatchStatistics.Rating
import MatchStatistics.Calibration
import Conformance.Oracle

namespace MatchStatistics.Generate

open Conformance (nextSeed)

/-- The `index`-th number below `bound` drawn from `seed`. The low bits of the seed sequence repeat
quickly, so the high ones are used. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of the input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

/-- A record of `games` games with `mostDraws` draws at most. -/
def drawRecordOf (seed games mostDraws : Nat) : Record :=
  let draws := if draw seed 0 3 = 0 then 0 else draw seed 1 (min games mostDraws + 1)
  let decided := games - draws
  match draw seed 2 12 with
  | 0 => ⟨games, 0, 0⟩
  | 1 => ⟨0, 0, games⟩
  | 2 => ⟨0, min games mostDraws, games - min games mostDraws⟩
  | 3 | 4 | 5 =>
    let wins := min decided (decided / 2 + draw seed 3 (decided / 8 + 2))
    ⟨wins, draws, decided - wins⟩
  | _ =>
    let wins := draw seed 3 (decided + 1)
    ⟨wins, draws, decided - wins⟩

def genRecord (seed size : Nat) : Record :=
  let seed := branch seed 0
  let most := match draw seed 0 4 with
    | 0 => 12
    | 1 => 60
    | 2 => 300
    | _ => size
  let games := if draw seed 1 24 = 0 then 0 else min size (1 + draw seed 2 most)
  drawRecordOf (branch seed 0) games games

def Record.times (r : Record) (k : Nat) : Record := ⟨k * r.wins, k * r.draws, k * r.losses⟩

/-- Another record with as many games, whose points are close. -/
def nudge (seed : Nat) (r : Record) : Record :=
  let moved := min r.losses (1 + draw seed 0 (r.games / 6 + 2))
  let drawn := min r.draws (draw seed 1 3)
  if draw seed 2 3 = 0 then ⟨r.wins + drawn, r.draws - drawn, r.losses⟩
  else ⟨r.wins + moved, r.draws, r.losses - moved⟩

/-- Few of the comparisons are large, and those have few draws, because the time to count the ways grows with the
wins times the draws. -/
def genComparison (seed size : Nat) : Comparison :=
  let seed := branch seed 0
  let scale := draw seed 0 64
  let most := if scale < 4 then size else if scale < 12 then 200 else if scale < 32 then 60 else 14
  let mostDraws := if scale < 4 then 25 else 60
  let games := min size (1 + draw seed 1 most)
  let first := drawRecordOf (branch seed 0) games mostDraws
  let second := match draw seed 2 16 with
    | 0 => first
    | 1 => first.swap
    | 2 => Record.times first 2
    | 3 => if draw seed 3 4 = 0 then ⟨0, 0, 0⟩ else drawRecordOf (branch seed 1) (1 + draw seed 4 4) mostDraws
    | 4 | 5 => nudge (branch seed 1) first
    | 6 | 7 => nudge (branch seed 1) (Record.times first (2 + draw seed 3 2))
    | 8 | 9 | 10 => drawRecordOf (branch seed 1) games mostDraws
    | _ => drawRecordOf (branch seed 1) (min size (1 + draw seed 4 most)) mostDraws
  let second := if size < second.games then first else second
  let first := if draw seed 5 64 = 0 then ⟨0, 0, 0⟩ else first
  if draw seed 6 2 = 0 then ⟨first, second⟩ else ⟨second, first⟩

def quarters (n : Int) : Rat := (n : Rat) / 4

/-- Between `-bound` and `bound`. -/
def drawSigned (seed index bound : Nat) : Int := (draw seed index (2 * bound + 1) : Int) - bound

/-- Ratings are multiples of a quarter, because the time to judge grows with the denominator. -/
def drawRatings (seed : Nat) : Ratings :=
  let own : Int := match draw seed 0 6 with
    | 0 => 6400
    | 1 => drawSigned seed 1 2000
    | 2 => (draw seed 1 16000 : Int)
    | _ => 4000 + (draw seed 1 6000 : Int)
  let gap : Int := match draw seed 2 12 with
    | 0 => 0
    | 1 | 2 => drawSigned seed 3 40
    | 3 => (if draw seed 4 2 = 0 then 1600 else -1600) + drawSigned seed 3 12
    | 4 | 5 => drawSigned seed 3 16000
    | 6 | 7 => drawSigned seed 3 4000
    | _ => drawSigned seed 3 1600
  ⟨quarters own, quarters (own + gap)⟩

def genPairing (seed _size : Nat) : Pairing :=
  let r := drawRatings (branch seed 0)
  ⟨r.first, r.second⟩

def drawOutcome (seed index : Nat) : Outcome :=
  match draw seed index 3 with
  | 0 => .win
  | 1 => .draw
  | _ => .loss

def genGame (seed _size : Nat) : Game :=
  let seed := branch seed 0
  ⟨drawRatings (branch seed 0), drawOutcome seed 0⟩

/-- `units` times 2^-24. Every such number is a `float`. -/
def makePrediction (units : Nat) (outcome : Outcome) : Prediction where
  probability := ((min units 16777216 : Nat) : Rat) / 16777216
  outcome := outcome
  probability_nonneg := by
    rw [Rat.div_def]
    exact Rat.mul_nonneg Rat.natCast_nonneg (by decide +kernel)
  probability_le_one := by
    have h : ((min units 16777216 : Nat) : Rat) ≤ (16777216 : Nat) := Rat.natCast_le_natCast.mpr (by omega)
    have := Rat.mul_le_mul_of_nonneg_right (c := (16777216 : Rat)⁻¹) h (by decide +kernel)
    have one : ((16777216 : Nat) : Rat) * (16777216 : Rat)⁻¹ = 1 := by decide +kernel
    rw [Rat.div_def]
    exact one ▸ this

/-- The closest units on both sides of a tenth. -/
def drawEdge (seed : Nat) : Nat := (draw seed 1 11) * 16777216 / 10 + draw seed 2 2

/-- `center` is where the narrow lists are. -/
def drawPrediction (narrow : Bool) (center seed : Nat) : Prediction :=
  let units := match draw seed 0 10 with
    | 0 => drawEdge seed
    | 1 => match draw seed 1 6 with
      | 0 => 0
      | 1 | 2 => 16777216
      | _ => 8388608
    | _ => if narrow then center + draw seed 1 2000000 else draw seed 1 16777217
  let likely := draw seed 3 16777216 < units
  let outcome := match draw seed 4 5 with
    | 0 => .draw
    | 1 => drawOutcome seed 5
    | _ => if likely then .win else .loss
  makePrediction units outcome

def genPredictions (seed size : Nat) : List Prediction :=
  let seed := branch seed 0
  let count := match draw seed 0 16 with
    | 0 => 0
    | 1 | 2 | 3 | 4 => 1 + draw seed 1 3
    | 5 => 1 + draw seed 1 size
    | _ => 1 + draw seed 1 40
  let narrow := draw seed 2 4 = 0
  (List.range (min size count)).map fun k => drawPrediction narrow (draw seed 3 14000000) (branch seed k)

end MatchStatistics.Generate
