import SelectionTracking.Basic

namespace SelectionTracking

inductive MaskSource where
  | selectionDelta
  | controlGroup

/-- How many bits of the current byte are still unread where the bit array starts. -/
def MaskSource.bitsLeft : MaskSource → Nat
  | .selectionDelta => 4
  | .controlGroup => 2

/-- A removal bit array as the replay parser gives it: all `length` bits read as one number. -/
structure Mask where
  source : MaskSource
  length : Nat
  value : Nat
  fits : value < 2 ^ length

/-- Where the bit of a position stands when the array is written as 8-bit numbers, highest bit
first; the last number is shorter when `length` is not a multiple of 8. -/
def writtenPlace (length position : Nat) : Nat :=
  let start := position / 8 * 8
  start + (min 8 (length - start) - 1 - (position - start))

/-- Where that bit stands in the bits the parser read. The game writes 32 bits at a time, so a byte
that holds the end of one block and the start of the next has its two parts in the other order. -/
def readPlace (source : MaskSource) (length place : Nat) : Nat :=
  let left := source.bitsLeft
  let ending := 8 - left
  let border := (place + ending) / 32 * 32
  let starting := min left (length - border)
  if border = 0 ∨ length ≤ border ∨ border + starting ≤ place then place
  else if place < border then place + starting
  else place - ending

/-- Whether the bit of a position is set. -/
def Mask.marks (mask : Mask) (position : Nat) : Bool :=
  let place := readPlace mask.source mask.length (writtenPlace mask.length position)
  mask.value.testBit (mask.length - 1 - place)

/-- `out` holds exactly the marked positions, in increasing order. -/
def IsMarkedPositions (mask : Mask) (out : List Nat) : Prop :=
  Ascending out ∧
  (∀ position ∈ out, position < mask.length ∧ mask.marks position) ∧
  (∀ position < mask.length, mask.marks position → position ∈ out)

instance (mask : Mask) (out : List Nat) : Decidable (IsMarkedPositions mask out) := by
  unfold IsMarkedPositions; infer_instance

def markedPositions (mask : Mask) : List Nat := (List.range mask.length).filter mask.marks

end SelectionTracking

open SelectionTracking in
theorem «R06-R3» : ∀ mask : Mask, IsMarkedPositions mask (markedPositions mask) := by
  intro mask
  refine ⟨List.pairwise_lt_range.filter _, fun position h => ?_, fun position h hm => ?_⟩
  · simpa [markedPositions] using h
  · simpa [markedPositions] using ⟨h, hm⟩
