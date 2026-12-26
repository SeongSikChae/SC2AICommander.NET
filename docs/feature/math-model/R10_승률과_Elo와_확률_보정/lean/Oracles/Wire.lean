import MatchStatistics.Interval
import MatchStatistics.Difference
import MatchStatistics.Rating
import MatchStatistics.Calibration
import Conformance.Oracle

namespace MatchStatistics.Wire

open Conformance (Codec parseNatArg)

def showFraction (q : Rat) : String := s!"{q.num}/{q.den}"

def parseSigned (s : String) : Option Int :=
  match s.toList with
  | '-' :: digits => (parseNatArg (String.ofList digits)).map fun n => -(n : Int)
  | _ => (parseNatArg s).map fun n => (n : Int)

def parseFraction (s : String) : Option Rat :=
  match s.splitOn "/" with
  | [numerator, denominator] => do
    let numerator ← parseSigned numerator
    let denominator ← parseNatArg denominator
    if denominator = 0 then none else some (mkRat numerator denominator)
  | _ => none

def showOption {α : Type} (item : α → String) (value : Option α) : String := (value.map item).getD "none"

def parseOption {α : Type} (item : String → Option α) (s : String) : Option (Option α) :=
  if s == "none" then some none else (item s).map some

def valueIn {α : Type} (names : List (String × α)) (s : String) : Option α :=
  (names.find? fun entry => entry.1 == s).map (·.2)

def showRecord (r : Record) : String := s!"{r.wins} {r.draws} {r.losses}"

def parseRecord (s : String) : Option Record :=
  match s.splitOn " " with
  | [wins, draws, losses] => do return ⟨← parseNatArg wins, ← parseNatArg draws, ← parseNatArg losses⟩
  | _ => none

def showInterval (i : Interval) : String := s!"{showFraction i.lower} {showFraction i.upper}"

def parseInterval (s : String) : Option Interval :=
  match s.splitOn " " with
  | [lower, upper] => do return ⟨← parseFraction lower, ← parseFraction upper⟩
  | _ => none

def showComparison (c : Comparison) : String := s!"{showRecord c.first}|{showRecord c.second}"

def parseComparison (s : String) : Option Comparison :=
  match s.splitOn "|" with
  | [first, second] => do return ⟨← parseRecord first, ← parseRecord second⟩
  | _ => none

def leaders : List (String × Leader) := [("first", .first), ("second", .second), ("undecided", .undecided)]

def showLeader : Leader → String
  | .first => "first"
  | .second => "second"
  | .undecided => "undecided"

def showVerdict (v : Verdict) : String := s!"{showFraction v.pValue} {showLeader v.leader}"

def parseVerdict (s : String) : Option Verdict :=
  match s.splitOn " " with
  | [pValue, leader] => do return ⟨← parseFraction pValue, ← valueIn leaders leader⟩
  | _ => none

def showPairing (p : Pairing) : String := s!"{showFraction p.rating} {showFraction p.opponent}"

def parsePairing (s : String) : Option Pairing :=
  match s.splitOn " " with
  | [rating, opponent] => do return ⟨← parseFraction rating, ← parseFraction opponent⟩
  | _ => none

def outcomes : List (String × Outcome) := [("win", .win), ("draw", .draw), ("loss", .loss)]

def showOutcome : Outcome → String
  | .win => "win"
  | .draw => "draw"
  | .loss => "loss"

def showRatings (r : Ratings) : String := s!"{showFraction r.first} {showFraction r.second}"

def parseRatings (s : String) : Option Ratings :=
  match s.splitOn " " with
  | [first, second] => do return ⟨← parseFraction first, ← parseFraction second⟩
  | _ => none

def showGame (g : Game) : String := s!"{showRatings g.before} {showOutcome g.outcome}"

def parseGame (s : String) : Option Game :=
  match s.splitOn " " with
  | [first, second, outcome] => do
    return ⟨⟨← parseFraction first, ← parseFraction second⟩, ← valueIn outcomes outcome⟩
  | _ => none

def showPrediction (p : Prediction) : String := s!"{showFraction p.probability}:{showOutcome p.outcome}"

def parsePrediction (s : String) : Option Prediction :=
  match s.splitOn ":" with
  | [probability, outcome] => do
    let probability ← parseFraction probability
    let outcome ← valueIn outcomes outcome
    if valid : 0 ≤ probability ∧ probability ≤ 1 then some ⟨probability, outcome, valid.1, valid.2⟩ else none
  | _ => none

def showPredictions (predictions : List Prediction) : String :=
  if predictions.isEmpty then "-" else ",".intercalate (predictions.map showPrediction)

def parsePredictions (s : String) : Option (List Prediction) :=
  if s == "-" then some [] else (s.splitOn ",").mapM parsePrediction

def showBin (b : Bin) : String :=
  s!"{b.count}:{showOption (fun m => s!"{showFraction m.predicted}:{showFraction m.actual}") b.means}"

def parseBin (s : String) : Option Bin :=
  match s.splitOn ":" with
  | [count, "none"] => do return ⟨← parseNatArg count, none⟩
  | [count, predicted, actual] => do
    return ⟨← parseNatArg count, some ⟨← parseFraction predicted, ← parseFraction actual⟩⟩
  | _ => none

def showCalibration (c : Calibration) : String :=
  s!"{" ".intercalate (c.bins.map showBin)}|{showOption showFraction c.error}"

def parseCalibration (s : String) : Option Calibration :=
  match s.splitOn "|" with
  | [bins, error] => do return ⟨← (bins.splitOn " ").mapM parseBin, ← parseOption parseFraction error⟩
  | _ => none

def rateCodec : Codec Record (Option Rat) := ⟨showRecord, parseRecord, parseOption parseFraction⟩

def intervalCodec : Codec Record (Option Interval) := ⟨showRecord, parseRecord, parseOption parseInterval⟩

def verdictCodec : Codec Comparison (Option Verdict) := ⟨showComparison, parseComparison, parseOption parseVerdict⟩

def expectedCodec : Codec Pairing Rat := ⟨showPairing, parsePairing, parseFraction⟩

def updateCodec : Codec Game Ratings := ⟨showGame, parseGame, parseRatings⟩

def calibrationCodec : Codec (List Prediction) Calibration := ⟨showPredictions, parsePredictions, parseCalibration⟩

end MatchStatistics.Wire
