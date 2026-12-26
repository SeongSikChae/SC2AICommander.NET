import WorkerAssignment.Assignment
import WorkerAssignment.Transfer
import Conformance.Oracle

namespace WorkerAssignment.Generate

open Conformance (nextSeed)

/-- The `index`-th number below `bound` drawn from `seed`. The low bits of the seed sequence repeat
quickly, so the high ones are used. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of the input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

/-- Mineral seats go in twos and gas has three, as in the game. A site that cannot take workers has none. -/
def gameSite (seed bases : Nat) : Site :=
  let gas := draw seed 0 3 = 0
  { base := draw seed 1 bases
    resource := if gas then .gas else .mineral
    workers := draw seed 2 (if gas then 7 else 26)
    seats := if draw seed 3 6 = 0 then 0 else if gas then 3 else 2 * (1 + draw seed 4 8) }

/-- Small numbers, where many assignments are equally good up to the last aims. -/
def smallSite (seed bases : Nat) : Site :=
  { base := draw seed 0 bases
    resource := if draw seed 1 2 = 0 then .gas else .mineral
    workers := draw seed 2 5
    seats := draw seed 3 5 }

/-- One base has workers over its seats. It has empty seats of its own, and so has another base. Which of
the two comes first in the list is drawn. -/
def twoBases (seed : Nat) : List Site :=
  let spare := 1 + draw seed 0 3
  let kept := draw seed 1 4
  let first := draw seed 2 2
  let resource := fun index => if draw seed index 2 = 0 then Resource.gas else .mineral
  [⟨first, resource 3, kept, kept + 1 + draw seed 4 4⟩, ⟨1 - first, resource 5, kept, kept + 1 + draw seed 6 4⟩,
    ⟨0, resource 7, kept + spare, kept⟩].rotateLeft (draw seed 8 3)

def genMixed (seed size : Nat) : Economy :=
  let site := if draw seed 0 2 = 0 then gameSite else smallSite
  let bases := 1 + draw seed 1 4
  { sites := (List.range (draw seed 2 (size + 1))).map fun k => site (branch seed (k + 1)) bases
    idle := if draw seed 3 2 = 0 then 0 else draw seed 4 7 }

/-- `branch seed 0` runs one draw ahead of `seed`, so the choice uses the draw before its first one. -/
def genEconomy (seed size : Nat) : Economy :=
  let seed := branch seed 0
  if 3 ≤ size ∧ draw seed 0 8 = 0 then ⟨twoBases (branch seed 0), 0⟩ else genMixed (branch seed 0) size

def genChange (seed bases : Nat) : Change :=
  let kept := draw seed 1 4
  let moving := draw seed 2 6
  { base := draw seed 0 bases
    before := if draw seed 3 2 = 0 then kept + moving else kept
    after := if draw seed 3 2 = 0 then kept else kept + moving }

def swap (c : Change) : Change := ⟨c.base, c.after, c.before⟩

/-- Half of the inputs need no idle worker: one site gives what is missing. -/
def genRebalance (seed size : Nat) : Rebalance :=
  let seed := branch seed 0
  let bases := 1 + draw seed 1 4
  let drawn := (List.range (draw seed 2 (size + 1))).map fun k => genChange (branch seed (k + 1)) bases
  let sites := if workersBefore drawn ≤ workersAfter drawn then drawn else drawn.map swap
  let missing := workersAfter sites - workersBefore sites
  let closed := sites.modify (draw seed 3 (sites.length + 1)) fun c => { c with before := c.before + missing }
  let chosen := if draw seed 4 2 = 0 then closed else sites
  if covered : workersBefore chosen ≤ workersAfter chosen then ⟨chosen, covered⟩ else ⟨[], Nat.le_refl _⟩

end WorkerAssignment.Generate
