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

/-- The tags that one input draws from, and the most that one `select` adds. -/
structure Supply where
  pool : List Nat
  mostAdded : Nat

/-- Few tags, so that events meet the same tags again. -/
def fewTags : Supply := ⟨tagPool, 5⟩

/-- Enough more tags for lists of more than 64. -/
def manyTags : Supply := ⟨tagPool ++ (List.range 96).map fun i => (i + 100) * 2 ^ 18 + 1, 48⟩

/-- One input in eight has many tags. -/
def supplyOf (seed : Nat) : Supply := if draw seed 3 8 = 0 then manyTags else fewTags

def genTags (pool : List Nat) (seed count : Nat) : List Nat :=
  (List.range count).map fun i => pool.getD (draw seed i pool.length) 0

/-- `items`, one time in four with some of them a second time and in another order. Removal
positions and the tags of a command mean the same either way. -/
def scrambled (seed : Nat) (items : List Nat) : List Nat :=
  if draw seed 0 4 != 0 then items
  else
    let repeated := items ++ someOf 2 (branch seed 1) items
    let keyed := repeated.zipIdx.map fun (item, place) => (branch (branch seed 2) place, item)
    (keyed.mergeSort fun a b => a.1 ≤ b.1).map (·.2)

/-- Positions that a list of `length` tags does not have: mostly none, else the first one past its
end, one further away, or both. -/
def genOutside (seed length : Nat) : List Nat :=
  match draw seed 0 12 with
  | 0 => [length]
  | 1 => [length + 1 + draw seed 1 9]
  | 2 => [length, length + 1 + draw seed 1 9]
  | _ => []

/-- Mostly positions that a list of `length` tags has. -/
def genPositions (seed length : Nat) : List Nat :=
  scrambled (branch seed 2)
    (someOf (draw seed 0 6 + 1) (branch seed 1) (List.range length) ++ genOutside (branch seed 3) length)

def genRemoval (seed length : Nat) : Removal :=
  let positions := genPositions (branch seed 0) length
  match draw seed 1 8 with
  | 0 => .drop []
  | 1 => .drop []
  | 2 => .keep []
  | 3 => .keep positions
  | 4 => .keep positions
  | _ => .drop positions

def genEventFor (supply : Supply) (seed : Nat) (board : Board) (group : Fin 10) : Event :=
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
      (genTags supply.pool (branch seed 3) (draw seed 4 (supply.mostAdded + 1)))

/-- All events of one input meet in three groups, which `groups` picks, so that one group is used by
several of them. -/
def genEvent (supply : Supply) (groups seed : Nat) (board : Board) : Event :=
  genEventFor supply (branch seed 0) board (Fin.ofNat 10 (draw groups (draw seed 1 3) 10))

def genEventsFrom (supply : Supply) (groups seed : Nat) : Nat → Board → List Event
  | 0, _ => []
  | count + 1, board =>
    let event := genEvent supply groups (branch seed count) board
    event :: genEventsFrom supply groups seed count (apply board event)

/-- At most `size` events. -/
def genEvents (seed size : Nat) : List Event :=
  genEventsFrom (supplyOf seed) (branch seed 0) (branch seed 1) (draw seed 2 (size + 1)) Board.empty

/-- The units alive at a command: now and then none. -/
def genAlive (seed : Nat) (pool : List Nat) : List Nat :=
  if draw seed 0 8 = 0 then [] else scrambled (branch seed 2) (someOf 6 (branch seed 1) pool)

def genEntriesFrom (supply : Supply) (groups seed : Nat) : Nat → Board → List Entry
  | 0, _ => []
  | count + 1, board =>
    let part := branch seed count
    if draw part 0 3 = 0 then
      .command (genAlive (branch part 1) supply.pool) :: genEntriesFrom supply groups seed count board
    else
      let event := genEvent supply groups (branch part 1) board
      .change event :: genEntriesFrom supply groups seed count (apply board event)

/-- At most `size` entries. -/
def genEntries (seed size : Nat) : List Entry :=
  genEntriesFrom (supplyOf seed) (branch seed 0) (branch seed 1) (draw seed 2 (size + 1)) Board.empty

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
