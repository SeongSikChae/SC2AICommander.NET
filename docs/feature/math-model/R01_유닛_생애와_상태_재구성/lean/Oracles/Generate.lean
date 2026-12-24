import Conformance.Oracle
import UnitLifecycle.StateAt
import UnitLifecycle.Diff

namespace UnitLifecycle.Generate

open Conformance (nextSeed)

/-- The low bits of the seed sequence repeat quickly, so choices are drawn from the high ones. -/
def pick (seed bound : Nat) : Nat := seed / 2 ^ 32 % bound

/-- The replay form of a tag: an index that is used again after a death, and a recycle count. -/
def tagOf (index recycle : Nat) : Nat := index * 2 ^ 18 + recycle

/-- Few tags, some sharing an index and some past 31 bits, so that reuse and events that do
not fit come up often. -/
def genTag (seed : Nat) : Nat :=
  let r := pick seed 6
  tagOf ([1, 2, 16383].getD (r / 2) 1) (r % 2 + 1)

def genType (seed : Nat) : Nat := [45, 48, 19, 47].getD (pick seed 4) 45

/-- Two players and the neutral owner. -/
def genOwner (seed : Nat) : Nat := [1, 2, 16].getD (pick seed 3) 1

def genChange (kindSeed typeSeed ownerSeed : Nat) : Change :=
  let type := genType typeSeed
  let owner := genOwner ownerSeed
  match pick kindSeed 8 with
  | 0 => .born type owner
  | 1 => .born type owner
  | 2 => .init type owner
  | 3 => .init type owner
  | 4 => .done
  | 5 => .typeChange type
  | 6 => .ownerChange owner
  | _ => .died

/-- Loops grow by 0, 1 or 2, so that several events often share one loop. -/
def genEvents : Nat → Nat → Nat → List Event
  | 0, _, _ => []
  | count + 1, loop, seed =>
    let s1 := nextSeed seed
    let s2 := nextSeed s1
    let s3 := nextSeed s2
    let s4 := nextSeed s3
    let s5 := nextSeed s4
    let now := loop + pick s1 3
    ⟨now, genTag s2, genChange s3 s4 s5⟩ :: genEvents count now s5

theorem le_loop_genEvents (count loop seed : Nat) :
    ∀ e ∈ genEvents count loop seed, loop ≤ e.loop := by
  induction count generalizing loop seed with
  | zero => simp [genEvents]
  | succ count ih =>
    intro e he
    rcases List.mem_cons.mp he with rfl | he
    · exact Nat.le_add_right _ _
    · exact Nat.le_trans (Nat.le_add_right _ _) (ih _ _ e he)

theorem chronological_genEvents (count loop seed : Nat) :
    ((genEvents count loop seed).map (·.loop)).Pairwise (· ≤ ·) := by
  rw [List.pairwise_map]
  induction count generalizing loop seed with
  | zero => exact List.Pairwise.nil
  | succ count ih => exact List.pairwise_cons.mpr ⟨le_loop_genEvents _ _ _, ih _ _⟩

/-- At most `size` events; the asked loop runs from 0 to just past the last event. -/
def genQuery (seed size : Nat) : Query :=
  let s1 := nextSeed seed
  let s2 := nextSeed s1
  let count := pick seed (size + 1)
  let events := genEvents count 0 s2
  ⟨events, chronological_genEvents _ _ _, pick s1 (((events.getLast?.map (·.loop)).getD 0) + 2)⟩

def State.empty : State := ⟨[], List.Pairwise.nil⟩

def State.put (u : LiveUnit) (s : State) : State :=
  ⟨UnitLifecycle.put u s.units, ascending_put u s.units s.ascending⟩

/-- Two neighbouring positions share an index and differ in the recycle count. Index 8192 is where a
tag no longer fits in 31 bits. -/
def tagAt (position : Nat) : Nat := tagOf (position / 2 + 8191) (position % 2 + 1)

/-- Absent, under construction or complete, each with probability 1/3. -/
def addUnit (position presenceSeed typeSeed ownerSeed : Nat) (s : State) : State :=
  let type := genType typeSeed
  let owner := genOwner ownerSeed
  match pick presenceSeed 3 with
  | 0 => s
  | 1 => State.put ⟨tagAt position, type, owner, false⟩ s
  | _ => State.put ⟨tagAt position, type, owner, true⟩ s

def genUnits : Nat → Nat → State
  | 0, _ => State.empty
  | count + 1, seed =>
    let s1 := nextSeed seed
    let s2 := nextSeed s1
    let s3 := nextSeed s2
    addUnit count s1 s2 s3 (genUnits count s3)

/-- At most `size` units. -/
def genState (seed size : Nat) : State := genUnits (pick seed (size + 1)) (nextSeed seed)

/-- At most `size` different tags over the two moments. -/
def genMoments (seed size : Nat) : Moments :=
  let count := pick seed (size + 1)
  let s1 := nextSeed seed
  ⟨genUnits count s1, genUnits count (nextSeed s1 + 1)⟩

end UnitLifecycle.Generate
