import Conformance.Oracle
import UnitMemory.Read
import UnitMemory.Snapshots

namespace UnitMemory.Wire

open Conformance (Codec parseNatArg)

def showList {α : Type} (item : α → String) (items : List α) : String :=
  if items.isEmpty then "-" else ";".intercalate (items.map item)

def parseList {α : Type} (item : String → Option α) (s : String) : Option (List α) :=
  if s == "-" then some [] else (s.splitOn ";").mapM item

def showFlag (b : Bool) : String := if b then "1" else "0"

def parseFlag (s : String) : Option Bool :=
  if s == "1" then some true else if s == "0" then some false else none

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

def valueIn {α : Type} (names : List (String × α)) (s : String) : Option α :=
  (names.find? fun entry => entry.1 == s).map (·.2)

def showSide : Side → String
  | .own => "own"
  | .enemy => "enemy"
  | .neutral => "neutral"

def parseSide : String → Option Side := valueIn [("own", .own), ("enemy", .enemy), ("neutral", .neutral)]

def showPlace : Place → String
  | .unchecked => "unchecked"
  | .snapshot => "snapshot"
  | .empty => "empty"

def parsePlace : String → Option Place :=
  valueIn [("unchecked", .unchecked), ("snapshot", .snapshot), ("empty", .empty)]

def showDisplay : Display → String
  | .visible => "visible"
  | .hidden => "hidden"
  | .snapshot => "snapshot"
  | .placeholder => "placeholder"

def parseDisplay : String → Option Display :=
  valueIn [("visible", .visible), ("hidden", .hidden), ("snapshot", .snapshot), ("placeholder", .placeholder)]

def showUnit (u : LiveUnit) : String := s!"{u.tag} {u.type} {u.owner} {showFlag u.complete}"

def parseUnit (s : String) : Option LiveUnit :=
  match s.splitOn " " with
  | [tag, type, owner, complete] =>
    do return ⟨← parseNatArg tag, ← parseNatArg type, ← parseNatArg owner, ← parseFlag complete⟩
  | _ => none

def showRemembered (r : Remembered) : String :=
  s!"{r.tag} {showSide r.side} {r.type} {r.owner} {showFlag r.complete} {showFraction r.x} {showFraction r.y} " ++
    s!"{r.seen} {showPlace r.place}"

def parseRemembered (s : String) : Option Remembered :=
  match s.splitOn " " with
  | [tag, side, type, owner, complete, x, y, seen, place] => do
    return ⟨← parseNatArg tag, ← parseSide side, ← parseNatArg type, ← parseNatArg owner, ← parseFlag complete,
      ← parseFraction x, ← parseFraction y, ← parseNatArg seen, ← parsePlace place⟩
  | _ => none

def showSighting (v : Sighting) : String :=
  s!"{v.tag} {showSide v.side} {v.type} {v.owner} {showFlag v.complete} {showFraction v.x} {showFraction v.y}"

def parseSighting (s : String) : Option Sighting :=
  match s.splitOn " " with
  | [tag, side, type, owner, complete, x, y] => do
    return ⟨← parseNatArg tag, ← parseSide side, ← parseNatArg type, ← parseNatArg owner, ← parseFlag complete,
      ← parseFraction x, ← parseFraction y⟩
  | _ => none

def showSnapshot (q : Snapshot) : String :=
  s!"{q.tag} {showSide q.side} {q.type} {showFlag q.complete} {showFraction q.x} {showFraction q.y}"

def parseSnapshot (s : String) : Option Snapshot :=
  match s.splitOn " " with
  | [tag, side, type, complete, x, y] => do
    return ⟨← parseNatArg tag, ← parseSide side, ← parseNatArg type, ← parseFlag complete,
      ← parseFraction x, ← parseFraction y⟩
  | _ => none

def showLine (l : UnitLine) : String :=
  s!"{l.tag} {showDisplay l.display} {showSide l.side} {l.type} {l.owner} " ++
    s!"{(l.progress.map showFraction).getD "none"} {showFraction l.x} {showFraction l.y}"

def parseLine (s : String) : Option UnitLine :=
  match s.splitOn " " with
  | [tag, display, side, type, owner, progress, x, y] => do
    let progress ← if progress == "none" then some none else (parseFraction progress).map some
    return ⟨← parseNatArg tag, ← parseDisplay display, ← parseSide side, ← parseNatArg type, ← parseNatArg owner,
      progress, ← parseFraction x, ← parseFraction y⟩
  | _ => none

def showCell (c : Nat × Nat) : String := s!"{c.1} {c.2}"

def parseCell (s : String) : Option (Nat × Nat) :=
  match s.splitOn " " with
  | [x, y] => do return (← parseNatArg x, ← parseNatArg y)
  | _ => none

def showTags : List Nat → String := showList toString

def showMemory (m : Memory) : String :=
  s!"{showList showUnit m.own}|{showList showRemembered m.others}|{showTags m.linked}"

def parseMemory (own others linked : String) : Option Memory := do
  return ⟨← parseList parseUnit own, ← parseList parseRemembered others, ← parseList parseNatArg linked⟩

def showSightings (s : Sightings) : String :=
  s!"{showTags s.dead}|{showList showSighting s.shown}|{showList showSnapshot s.snapshots}"

def parseSightings (dead shown snapshots : String) : Option Sightings := do
  return ⟨← parseList parseNatArg dead, ← parseList parseSighting shown, ← parseList parseSnapshot snapshots⟩

def showReading (r : Reading) : String :=
  s!"{r.opponent}|{showMemory r.memory}|{showTags r.dead}|{showList showLine r.lines}"

def parseReading (s : String) : Option Reading :=
  match s.splitOn "|" with
  | [opponent, own, others, linked, dead, lines] => do
    let opponent ← parseNatArg opponent
    let memory ← parseMemory own others linked
    let dead ← parseList parseNatArg dead
    let lines ← parseList parseLine lines
    if valid : _ then some ⟨opponent, memory, dead, lines, valid⟩ else none
  | _ => none

def showStep (s : Step) : String :=
  s!"{s.loop}|{showList showCell s.visible}|{showMemory s.memory}|{showSightings s.sightings}"

def parseStep (s : String) : Option Step :=
  match s.splitOn "|" with
  | [loop, visible, own, others, linked, dead, shown, snapshots] => do
    let loop ← parseNatArg loop
    let visible ← parseList parseCell visible
    let memory ← parseMemory own others linked
    let sightings ← parseSightings dead shown snapshots
    if valid : _ then some ⟨loop, visible, memory, sightings, valid⟩ else none
  | _ => none

def parseSightingsLine (s : String) : Option Sightings :=
  match s.splitOn "|" with
  | [dead, shown, snapshots] => parseSightings dead shown snapshots
  | _ => none

def showPair (p : Pair) : String := s!"{p.tag} {p.snapshot}"

def parsePair (s : String) : Option Pair :=
  match s.splitOn " " with
  | [tag, snapshot] => do return ⟨← parseNatArg tag, ← parseNatArg snapshot⟩
  | _ => none

def showSnapshotReading (r : SnapshotReading) : String :=
  s!"{showList showPair r.pairs}|{showTags r.linked}|{showList showSnapshot r.unidentified}"

def parseSnapshotReading (s : String) : Option SnapshotReading :=
  match s.splitOn "|" with
  | [pairs, linked, unidentified] => do
    return ⟨← parseList parsePair pairs, ← parseList parseNatArg linked, ← parseList parseSnapshot unidentified⟩
  | _ => none

def sightingsCodec : Codec Reading Sightings := ⟨showReading, parseReading, parseSightingsLine⟩

def ownCodec : Codec Step (List LiveUnit) := ⟨showStep, parseStep, parseList parseUnit⟩

def othersCodec : Codec Step (List Remembered) := ⟨showStep, parseStep, parseList parseRemembered⟩

def snapshotsCodec : Codec Step SnapshotReading := ⟨showStep, parseStep, parseSnapshotReading⟩

end UnitMemory.Wire
