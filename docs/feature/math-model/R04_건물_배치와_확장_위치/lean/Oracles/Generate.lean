import BuildingPlacement.Creep
import BuildingPlacement.Expansion
import BuildingPlacement.Power
import BuildingPlacement.Room
import BuildingPlacement.TownHall
import Conformance.Oracle

namespace BuildingPlacement.Generate

open Conformance (nextSeed)

/-- The `index`-th number below `bound` drawn from `seed`. The low bits of the seed sequence repeat
quickly, so the high ones are used. -/
def draw (seed index bound : Nat) : Nat := (index + 1).repeat nextSeed seed / 2 ^ 32 % bound

/-- A seed for a part of the input, away from the sequence that `draw seed` runs through. The seeds of
successive inputs follow each other in that sequence, so each input starts from a branch too. -/
def branch (seed index : Nat) : Nat := nextSeed ((seed + (index + 1) * 11400714819323198485) % 2 ^ 64)

def drawFrom {α : Type} (seed index : Nat) (values : List α) (fallback : α) : α :=
  values.getD (draw seed index values.length) fallback

/-- A number from `low` to `high`. -/
def between (seed index : Nat) (low high : Int) : Int := low + draw seed index ((high - low).toNat + 1)

def many {α : Type} (seed count : Nat) (item : Nat → α) : List α :=
  (List.range count).map fun index => item (branch seed index)

abbrev Side := { side : Nat // 0 < side }

/-- The square whose lowest cell is `(left, bottom)`. -/
def squareAt (left bottom : Int) (side : Side) : Footprint :=
  ⟨2 * left + side.val, 2 * bottom + side.val, side.val, side.property, by omega⟩

/-- Mostly the sides that buildings have. -/
def genSide (seed index : Nat) : Side :=
  match draw seed index 10 with
  | 0 | 1 => ⟨1, by decide⟩
  | 2 | 3 => ⟨2, by decide⟩
  | 4 | 5 | 6 => ⟨3, by decide⟩
  | 7 | 8 => ⟨5, by decide⟩
  | _ => ⟨draw seed (index + 1) 8 + 1, Nat.succ_pos _⟩

def genFootprint (seed _size : Nat) : Footprint :=
  let seed := branch seed 0
  let side := genSide seed 0
  let reach : Int := if draw seed 2 8 = 0 then 100000 else 12
  squareAt (between seed 3 (-reach) reach) (between seed 4 (-reach) reach) side

/-- The cells from `(left, bottom)` on, `columns` wide and `rows` high. -/
structure Patch where
  left : Int
  bottom : Int
  columns : Nat
  rows : Nat

def Patch.has (p : Patch) (x y : Int) : Bool :=
  decide (p.left ≤ x ∧ x < p.left + p.columns ∧ p.bottom ≤ y ∧ y < p.bottom + p.rows)

/-- `ground` everywhere but in the patches. -/
def gridOf (width height : Nat) (ground : Bool) (patches : List Patch) : Grid :=
  ⟨width, height,
    Array.ofFn (n := width * height) fun i =>
      if patches.any (·.has (i.val % width : Nat) (i.val / width : Nat)) then !ground else ground,
    Array.size_ofFn⟩

/-- Where a square of side `side` goes along one axis of a grid; now and then over the edge. -/
def genStart (seed index side limit : Nat) : Int :=
  match draw seed index 20 with
  | 0 => -1
  | 1 => (limit : Int) - side + 1
  | 2 => 0
  | 3 => (limit : Int) - side
  | 4 => between seed (index + 1) (-(side : Int) - 1) limit
  | _ => between seed (index + 1) 0 (max 0 ((limit : Int) - side))

/-- A patch that covers one cell in or next to the square, or that has an edge near it. -/
def genPatch (seed : Nat) (left bottom : Int) (side : Nat) : Patch :=
  let x := between seed 0 (left - 1) (left + side)
  let y := between seed 1 (bottom - 1) (bottom + side)
  match draw seed 2 4 with
  | 0 | 1 => ⟨x, y, 1, 1⟩
  | 2 => ⟨x, bottom - 3, draw seed 3 12 + 1, side + 6⟩
  | _ => ⟨left - 3, y, side + 6, draw seed 3 12 + 1⟩

/-- A building that shares an edge, a corner, a strip or more with the square, or stands near it. -/
def genOther (left bottom : Int) (side : Nat) (seed : Nat) : Footprint :=
  let other := genSide seed 0
  let near (start : Int) (index : Nat) : Int :=
    match draw seed index 8 with
    | 0 | 1 => start - other.1
    | 2 | 3 => start + side
    | 4 => start - other.1 + 1
    | 5 => start + side - 1
    | 6 => between seed (index + 1) (start - other.1 + 1) (start + side - 1)
    | _ => between seed (index + 1) (start - other.1 - 3) (start + side + 3)
  squareAt (near left 2) (near bottom 4) other

def genRoom (seed size : Nat) : Room :=
  let seed := branch seed 0
  let side := genSide seed 0
  let width := draw seed 2 14 + 4
  let height := draw seed 3 14 + 4
  let left := genStart seed 4 side.1 width
  let bottom := genStart seed 6 side.1 height
  let patches := many (branch seed 0) (drawFrom seed 8 [0, 0, 0, 1, 1, 2] 0) fun s => genPatch s left bottom side.1
  let others := many (branch seed 1) (min (drawFrom seed 9 [0, 1, 1, 2, 3, 5] 0) size) (genOther left bottom side.1)
  ⟨gridOf width height true patches, squareAt left bottom side, others⟩

def genCreepSite (seed _size : Nat) : CreepSite :=
  let seed := branch seed 0
  let side := genSide seed 0
  let width := draw seed 2 14 + 4
  let height := draw seed 3 14 + 4
  let left := genStart seed 4 side.1 width
  let bottom := genStart seed 6 side.1 height
  let patches := many (branch seed 0) (drawFrom seed 8 [0, 1, 1, 1, 2] 0) fun s => genPatch s left bottom side.1
  ⟨drawFrom seed 9 [.needed, .needed, .forbidden, .forbidden, .ignored] .ignored,
    gridOf width height (draw seed 10 2 = 0) patches, squareAt left bottom side⟩

/-- As far as places on a map are apart, in 1/4096 of a cell. -/
def reach : Nat := 200 * 4096

/-- Often as far from `(x, y)` as the range goes, or one step nearer or farther. Ranges that are
multiples of 5 and 13 have such points off the axes too. A few are far across the map. -/
def genSource (x y : Int) (seed : Nat) : PowerSource :=
  let range := drawFrom seed 0 [26624, 26624, 15360, 15360, 5 * (draw seed 1 6000 + 1)] 0
  let (along, across) : Nat × Nat :=
    match draw seed 2 7 with
    | 0 | 1 => (range, 0)
    | 2 | 3 => if range % 13 = 0 then (range / 13 * 5, range / 13 * 12) else (range / 5 * 3, range / 5 * 4)
    | 4 => (draw seed 3 reach, draw seed 4 reach)
    | _ => (draw seed 3 (range + 4096), draw seed 4 (range + 4096))
  let dx := along + between seed 5 (-1) 1
  let dy : Int := across
  let (dx, dy) := if draw seed 6 2 = 0 then (dx, dy) else (dy, dx)
  ⟨if draw seed 7 2 = 0 then x + dx else x - dx, if draw seed 8 2 = 0 then y + dy else y - dy, range,
    draw seed 9 3, draw seed 10 3 = 0⟩

def genPowerSite (seed size : Nat) : PowerSite :=
  let seed := branch seed 0
  let x := between seed 0 (-4096) reach
  let y := between seed 1 (-4096) reach
  ⟨x, y, draw seed 2 3, many (branch seed 0) (min (drawFrom seed 3 [0, 1, 1, 2, 3, 6] 0) size) (genSource x y)⟩

/-- The town hall whose lowest cell is `(left, bottom)`. -/
def townHallFrom (left bottom : Int) : TownHall := ⟨2 * left + 5, 2 * bottom + 5, by omega⟩

/-- The resource with its lowest cell at `(left, bottom)`. -/
def resourceAt (kind : ResourceKind) (left bottom : Int) : Resource :=
  ⟨kind, 2 * left + kind.width, 2 * bottom + kind.height, by omega⟩

/-- A resource with `columns` and `rows` free between it and the town hall whose lowest cell is `(left, bottom)`. -/
def resourceBeside (kind : ResourceKind) (left bottom columns rows : Int) (west south : Bool) : Resource :=
  resourceAt kind
    (if west then left - columns - kind.width else left + 5 + columns)
    (if south then bottom - rows - kind.height else bottom + 5 + rows)

def genKind (seed index : Nat) : ResourceKind := if draw seed index 2 = 0 then .mineral else .geyser

def genNearResource (left bottom : Int) (seed : Nat) : Resource :=
  let free (index : Nat) : Int :=
    if draw seed index 3 = 0 then between seed (index + 1) (-3) 6 else between seed (index + 1) 1 3
  resourceBeside (genKind seed 0) left bottom (free 1) (free 3) (draw seed 5 2 = 0) (draw seed 6 2 = 0)

def genTownHallSite (seed size : Nat) : TownHallSite :=
  let seed := branch seed 0
  let left := between seed 0 (-20) 200
  let bottom := between seed 1 (-20) 200
  ⟨townHallFrom left bottom,
    many (branch seed 0) (min (drawFrom seed 2 [0, 1, 1, 1, 2, 3, 8] 0) size) (genNearResource left bottom)⟩

/-- Resources around one place, most of them just far enough from it for a town hall. -/
def genGroup (width height size seed : Nat) : List Resource :=
  let left := between seed 0 (-3) ((width : Int) - 2)
  let bottom := between seed 1 (-3) ((height : Int) - 2)
  many (branch seed 0) (max 1 (min (drawFrom seed 2 [1, 1, 2, 3, 4, 8, 10] 1) size)) fun s =>
    let kind := if draw s 0 4 = 0 then .geyser else .mineral
    match draw s 1 8 with
    | 0 => resourceAt kind (between s 2 (-2) (width + 1)) (between s 3 (-2) (height + 1))
    | 1 | 2 => genNearResource left bottom s
    | 3 | 4 => resourceBeside kind left bottom 3 (between s 4 (-5) 2) (draw s 5 2 = 0) (draw s 6 2 = 0)
    | _ => resourceBeside kind left bottom (between s 4 (-5) 2) 3 (draw s 5 2 = 0) (draw s 6 2 = 0)

def genField (seed size : Nat) : Field :=
  let seed := branch seed 0
  let width := draw seed 0 24 + 4
  let height := draw seed 1 24 + 4
  let patches := many (branch seed 0) (drawFrom seed 2 [0, 1, 2, 3, 5] 0) fun s =>
    ⟨between s 0 (-1) width, between s 1 (-1) height, drawFrom s 2 [1, 1, 2, 6] 1, drawFrom s 3 [1, 1, 2, 6] 1⟩
  let groups := many (branch seed 1) (min (drawFrom seed 3 [0, 1, 1, 1, 2, 2, 3] 1) size) (genGroup width height size)
  ⟨gridOf width height true patches, groups⟩

end BuildingPlacement.Generate
