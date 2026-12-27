import Conformance.Oracle
import UnitMemory.Next

namespace UnitMemory.Generate

open Conformance (nextSeed)

/-- The low bits of the seed sequence repeat quickly, so choices are drawn from the high ones. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of an input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

def pick {α : Type} (seed index : Nat) (first : α) (rest : List α) : α :=
  (first :: rest).getD (draw seed index (rest.length + 1)) first

/-- Neighbouring positions share an index and differ in the recycle count; the later ones do not fit in
31 bits. -/
def unitTagAt (position : Nat) : Nat := (position / 2 + 8191) * 2 ^ 18 + position % 2 + 1

/-- A marine, buildings, and types that vanish without a death being reported: egg, larva, drone. -/
def types : List Nat := [48, 18, 21, 132, 103, 151, 104]

def genType (seed index : Nat) : Nat := pick seed index 48 types.tail

def genBuilding (seed index : Nat) : Nat := pick seed index 21 [21, 21, 18, 132]

/-- Few places: two in one cell, one on a cell border, and one whose coordinates are swapped. -/
def places : List (Rat × Rat) := [(3 / 2, 5 / 2), (7 / 4, 5 / 2), (5 / 2, 3 / 2), (3, 4), (4, 3), (9 / 2, 1 / 2)]

def genPlace (seed index : Nat) : Rat × Rat := pick seed index (3 / 2, 5 / 2) places.tail

def cells : List (Nat × Nat) := [(0, 4), (1, 2), (1, 3), (2, 1), (2, 2), (2, 4), (3, 3), (3, 4), (4, 0), (4, 3), (5, 1)]

def ownerOf (side : Side) : Nat :=
  match side with
  | .own => 1
  | .enemy => 2
  | .neutral => 16

def genForeign (seed index : Nat) : Side := pick seed index .enemy [.enemy, .neutral]

/-- The snapshots a case can use: at most one per place and side, with tags in neither order. -/
def snapshotSlots : List (Nat × (Rat × Rat) × Side) :=
  (places.zipIdx.flatMap fun (place, index) => [(2 * index, place, Side.enemy), (2 * index + 1, place, Side.neutral)])

def snapshotTag (slot seed : Nat) : Nat := 2 * 2 ^ 32 + (slot * 7 % 12 + 12 * draw seed 9 2 + 1) * 2 ^ 18 + 1

def genSnapshot (slot : Nat) (place : Rat × Rat) (side : Side) (seed : Nat) : Option Snapshot :=
  if draw seed 0 3 = 0 then
    some ⟨snapshotTag slot seed, side, genBuilding seed 1, draw seed 2 4 != 0, place.1, place.2⟩
  else none

/-- An own unit at a position, or none. `genRemembered` fills a position only from other values of the same draw, so no
tag is both own and remembered, which `Memory.Valid` forbids. -/
def genOwn (loop seed position : Nat) : Option LiveUnit :=
  if draw seed 0 6 < 2 ∧ 0 < loop then
    some ⟨unitTagAt position, genType seed 1, pick seed 2 1 [1, 1, 2], draw seed 3 3 != 0⟩
  else none

/-- `crowd` is a place where units of one side and few types gather, last seen in few loops, so that a snapshot
there has several units to choose from. -/
def genRemembered (loop : Nat) (crowd : Rat × Rat) (seed position : Nat) : Option Remembered :=
  if draw seed 0 6 < 2 ∨ draw seed 0 6 = 5 ∨ loop = 0 then none
  else
    let crowded := draw seed 8 2 = 0
    let side := if crowded then .enemy else genForeign seed 1
    let place := if crowded then crowd else genPlace seed 2
    some ⟨unitTagAt position, side, if crowded then genBuilding seed 3 else genType seed 3, if draw seed 4 5 = 0 then 3 else ownerOf side,
      draw seed 5 3 != 0, place.1, place.2, loop - 1 - draw seed 6 (if crowded then min loop 3 else loop), pick seed 7 .unchecked [.snapshot, .snapshot, .empty]⟩

/-- Early loops, where equal ones come up often, and loops up to half an hour. -/
def genLoop (seed index : Nat) : Nat := draw seed index (if draw seed (index + 1) 2 = 0 then 40 else 40320)

def genMemory (loop seed size : Nat) : Memory where
  own := (List.range size).filterMap fun i => genOwn loop (branch seed i) i
  others := (List.range size).filterMap fun i => genRemembered loop (genPlace seed 0) (branch seed i) i
  linked := collect id (snapshotSlots.filterMap fun (slot, _, _) =>
    let s := branch seed (size + slot)
    if draw s 0 3 = 0 then some (snapshotTag slot s) else none)

/-- The side of a shown unit, which now and then is not the side it had before. -/
def genSide (seed index : Nat) : Side := pick seed index .own [.own, .enemy, .enemy, .neutral]

def genSighting (memory : Memory) (seed position : Nat) : Option Sighting :=
  if draw seed 0 3 = 0 then
    let side :=
      if draw seed 1 4 = 0 then genSide seed 2
      else if memory.own.any (·.tag == unitTagAt position) then .own
      else ((memory.others.find? (·.tag == unitTagAt position)).map (·.side)).getD (genSide seed 2)
    let place := genPlace seed 3
    some ⟨unitTagAt position, side, genType seed 4, ownerOf side, draw seed 5 3 != 0, place.1, place.2⟩
  else none

def genSightings (memory : Memory) (seed size : Nat) : Sightings where
  dead := (List.range (size + 2)).filterMap fun i =>
    if draw (branch seed (3 * i)) 0 6 = 0 then some (unitTagAt i) else none
  shown := (List.range size).filterMap fun i => genSighting memory (branch seed (3 * i + 1)) i
  snapshots := collect (·.tag) ((snapshotSlots.take size).filterMap fun (slot, place, side) =>
    genSnapshot slot place side (branch seed (3 * slot + 2)))

def trivialStep : Step := ⟨0, [], .empty, ⟨[], [], []⟩, by decide⟩

/-- At most `size` units in memory, `size` shown units and `size` snapshots. -/
def genStep (seed size : Nat) : Step :=
  let seed := branch seed 0
  let count := draw seed 0 (size + 1)
  let loop := genLoop seed 1
  let visible := cells.filter fun c => draw (branch seed (c.1 * 8 + c.2)) 0 2 = 0
  let memory := genMemory loop (branch seed 100) count
  let sightings := genSightings memory (branch seed 101) count
  if valid : _ then ⟨loop, visible, memory, sightings, valid⟩ else trivialStep

def genProgress (seed index : Nat) : Option Rat :=
  pick seed index none [some 0, some (1 / 2), some (4095 / 4096), some 1, some 1]

/-- A unit line under a real tag. Its owner is missing now and then, whatever its side. -/
def genUnitLine (seed position : Nat) : Option UnitLine :=
  if draw seed 0 3 = 0 then none
  else
    let side := genSide seed 1
    let place := genPlace seed 2
    let display := pick seed 3 Display.visible [.hidden]
    some ⟨2 ^ 32 + unitTagAt position, display, side, genType seed 4,
      if draw seed 5 2 = 0 then 0 else ownerOf side, genProgress seed 6, place.1, place.2⟩

/-- A line that stands for no unit: a placeholder, or a line without a tag. -/
def genOtherLine (seed : Nat) : Option UnitLine :=
  let place := genPlace seed 1
  match draw seed 0 5 with
  | 0 => some ⟨0, .placeholder, .own, genType seed 2, 1, none, place.1, place.2⟩
  | 1 => some ⟨0, .visible, .enemy, 0, 0, none, place.1, place.2⟩
  | 2 => some ⟨2 ^ 32 + unitTagAt (draw seed 3 4), .placeholder, .own, genType seed 2, 1, none, place.1, place.2⟩
  | 3 => some ⟨0, .hidden, .enemy, genType seed 2, 2, some 1, place.1, place.2⟩
  | 4 => some ⟨0, .snapshot, .enemy, genType seed 2, 2, some 1, place.1, place.2⟩
  | _ => none

/-- A snapshot line. The low 32 bits of its tag can be those of a unit. -/
def genSnapshotLine (slot : Nat) (place : Rat × Rat) (side : Side) (seed : Nat) : Option UnitLine :=
  if draw seed 0 3 = 0 then
    some ⟨2 * 2 ^ 32 + unitTagAt ((slot * 7 + 3) % 12), .snapshot, side, genType seed 1, ownerOf side,
      genProgress seed 2, place.1, place.2⟩
  else none

/-- Lines in an order that is not the tag order. -/
def mix {α : Type} (seed : Nat) (items : List α) : List α :=
  let (front, back) := (items.zipIdx.partition fun entry => draw (branch seed entry.2) 0 2 = 0)
  (back.reverse ++ front).map (·.1)

def genLines (seed size : Nat) : List UnitLine :=
  mix (branch seed 0)
    ((List.range size).filterMap (fun i => genUnitLine (branch seed (3 * i + 1)) i) ++
      (List.range (size / 2)).filterMap (fun i => genOtherLine (branch seed (3 * i + 2))) ++
      (snapshotSlots.take size).filterMap fun (slot, place, side) =>
        genSnapshotLine slot place side (branch seed (3 * slot + 3)))

/-- Reported dead tags; the same unit can come twice. -/
def genDead (seed size : Nat) : List Nat :=
  mix (branch seed 0) ((List.range (size + 2)).flatMap fun i =>
    match draw (branch seed (i + 1)) 0 6 with
    | 0 => [2 ^ 32 + unitTagAt i]
    | 1 => [2 ^ 32 + unitTagAt i, unitTagAt i]
    | _ => [])

def trivialReading : Reading := ⟨2, .empty, [], [], by decide⟩

/-- At most `size` units in memory and `size` lines of units and of snapshots each. -/
def genReading (seed size : Nat) : Reading :=
  let seed := branch seed 0
  let count := draw seed 0 (size + 1)
  let memory := genMemory (genLoop seed 1) (branch seed 100) count
  let lines := genLines (branch seed 101) count
  let dead := genDead (branch seed 102) count
  let opponent := pick seed 3 2 [1, 3]
  if valid : _ then ⟨opponent, memory, dead, lines, valid⟩ else trivialReading

end UnitMemory.Generate
