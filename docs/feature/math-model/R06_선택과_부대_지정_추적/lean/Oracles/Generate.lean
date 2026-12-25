import SelectionTracking.Recipients
import SelectionTracking.MaskBits

namespace SelectionTracking.Generate

/-- The seed of the part `index` of the input that `seed` makes. The mixing steps are those of
SplitMix64, so that neither the parts of one input nor the inputs of neighbouring seeds resemble each
other. -/
def branch (seed index : Nat) : Nat :=
  let start := ((index + 1) * 0x9e3779b97f4a7c15 + seed) % 2 ^ 64
  let once := (start ^^^ (start >>> 30)) * 0xbf58476d1ce4e5b9 % 2 ^ 64
  let twice := (once ^^^ (once >>> 27)) * 0x94d049bb133111eb % 2 ^ 64
  twice ^^^ (twice >>> 31)

def draw (seed index bound : Nat) : Nat := branch seed index % bound

/-- Three uses of each index, so that ordering by index, by recycle count and by the whole tag all
differ. Index 8192 is where a tag no longer fits in 31 bits. -/
def tagPool : List Nat :=
  [1, 2, 3, 8191, 8192, 16383].flatMap fun index =>
    [1, 2, 3].map fun recycle => index * 2 ^ 18 + recycle

/-- Each item stays with probability `share / 8`. -/
def someOf {α : Type} (share seed : Nat) (items : List α) : List α :=
  (items.zipIdx.filter fun entry => draw seed entry.2 8 < share).map (·.1)

def genTags (seed count : Nat) : List Nat :=
  (List.range count).map fun i => tagPool.getD (draw seed i tagPool.length) 0

/-- Mostly positions that a list of `length` tags has; sometimes also the first one past its end or
one further away. -/
def genPositions (seed length : Nat) : List Nat :=
  someOf (draw seed 0 6 + 1) (branch seed 1) (List.range length) ++
    match draw seed 2 12 with
    | 0 => [length]
    | 1 => [length + 1 + draw seed 3 9]
    | _ => []

def genRemoval (seed length : Nat) : Removal :=
  let positions := genPositions (branch seed 0) length
  match draw seed 1 8 with
  | 0 => .drop []
  | 1 => .drop []
  | 2 => .keep []
  | 3 => .keep positions
  | 4 => .keep positions
  | _ => .drop positions

def genEventFor (seed : Nat) (board : Board) (group : Fin 10) : Event :=
  let forGroup := genRemoval (branch seed 0) board.groups[group].length
  match draw seed 1 16 with
  | 0 => .set group
  | 1 => .set group
  | 2 => .append group forGroup
  | 3 => .append group forGroup
  | 4 => .clear group
  | 5 => .setAndSteal group
  | 6 => .appendAndSteal group forGroup
  | 7 => .appendAndSteal group forGroup
  | 8 => .recall group forGroup
  | 9 => .recall group forGroup
  | 10 => .recall group forGroup
  | 11 => .recall group forGroup
  | _ =>
    .select (genRemoval (branch seed 2) board.selection.length)
      (genTags (branch seed 3) (draw seed 4 6))

/-- All events of one input meet in three groups, which `groups` picks, so that one group is used by
several of them. -/
def genEvent (groups seed : Nat) (board : Board) : Event :=
  genEventFor (branch seed 0) board (Fin.ofNat 10 (draw groups (draw seed 1 3) 10))

def genEventsFrom (groups seed : Nat) : Nat → Board → List Event
  | 0, _ => []
  | count + 1, board =>
    let event := genEvent groups (branch seed count) board
    event :: genEventsFrom groups seed count (apply board event)

/-- At most `size` events. -/
def genEvents (seed size : Nat) : List Event :=
  genEventsFrom (branch seed 0) (branch seed 1) (draw seed 2 (size + 1)) Board.empty

def genEntriesFrom (groups seed : Nat) : Nat → Board → List Entry
  | 0, _ => []
  | count + 1, board =>
    let part := branch seed count
    if draw part 0 3 = 0 then
      .command (someOf 6 (branch part 1) tagPool) :: genEntriesFrom groups seed count board
    else
      let event := genEvent groups (branch part 1) board
      .change event :: genEntriesFrom groups seed count (apply board event)

/-- At most `size` entries. -/
def genEntries (seed size : Nat) : List Entry :=
  genEntriesFrom (branch seed 0) (branch seed 1) (draw seed 2 (size + 1)) Board.empty

/-- A number made of `count` 32-bit pieces. -/
def genNumber (seed : Nat) : Nat → Nat
  | 0 => 0
  | count + 1 => genNumber seed count * 2 ^ 32 + draw seed count (2 ^ 32)

/-- At most `size` bits. -/
def genMask (seed size : Nat) : Mask :=
  let length := draw seed 0 (size + 1)
  let source := if draw seed 1 2 = 0 then MaskSource.selectionDelta else MaskSource.controlGroup
  ⟨source, length, genNumber (branch seed 2) (length / 32 + 1) % 2 ^ length,
    Nat.mod_lt _ (Nat.two_pow_pos length)⟩

end SelectionTracking.Generate
