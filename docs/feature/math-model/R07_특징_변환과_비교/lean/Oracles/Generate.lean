import Oracles.Wire

namespace FeatureTransform.Generate

/-- The seed of the part `index` of the input that `seed` makes. The mixing steps are those of
SplitMix64, so that neither the parts of one input nor the inputs of neighbouring seeds resemble each
other. -/
def branch (seed index : Nat) : Nat :=
  let start := ((index + 1) * 0x9e3779b97f4a7c15 + seed) % 2 ^ 64
  let once := (start ^^^ (start >>> 30)) * 0xbf58476d1ce4e5b9 % 2 ^ 64
  let twice := (once ^^^ (once >>> 27)) * 0x94d049bb133111eb % 2 ^ 64
  twice ^^^ (twice >>> 31)

def draw (seed index bound : Nat) : Nat := branch seed index % bound

def pick {α : Type} (seed index : Nat) (first : α) (rest : List α) : α :=
  (first :: rest).getD (draw seed index (rest.length + 1)) first

/-- Happens `share` times in 8. -/
def chance (seed index share : Nat) : Bool := draw seed index 8 < share

/-- A position mostly on or next to an edge of a cell or of the area. A 32-bit float holds each of
them exactly. -/
def genPosition (seed start length : Nat) : Rat :=
  let edge : Nat := pick seed 0 (start + 2 * draw seed 1 (length / 2 + 1))
    [start + draw seed 1 (length + 1), start, start + length]
  let moved : Rat := pick seed 2 0
    [1 / 4096, -(1 / 4096), 1 / 65536, -(1 / 65536), 1 / 2, 1, mkRat (draw seed 3 8192) 4096]
  let position := (edge : Rat) + moved
  if position < 0 then 0 else position

/-- Neither side of the area is longer than `size`, or than 1 if `size` is 0. -/
def genLocation (seed size : Nat) : Location :=
  let width := draw seed 0 (max 1 (min size 160)) + 1
  let height := draw seed 1 (max 1 (min size 160)) + 1
  let left := draw seed 2 41
  let bottom := draw seed 3 41
  (Wire.location left bottom (left + width) (bottom + height) (genPosition (branch seed 4) left width)
    (genPosition (branch seed 5) bottom height)).getD ⟨0, 0, 1, 1, 0, 0, by simp⟩

/-- The largest value that the game gives a field, if there is one. -/
def upperBound : Field → Option Nat
  | .gameLoop => none
  | .minerals => none
  | .vespene => none
  | .supplyUsed => some 200
  | .supplyCap => some 200
  | .workerCount => none
  | .mineralRate => none
  | .vespeneRate => none
  | .x => some 160
  | .y => some 160
  | .loopsSinceSeen => none
  | .inProgress => none
  | .ownUnits => none
  | .enemyUnits => none
  | .visibility => some 2

/-- No raw value is above `size`. Many are close to the constant of the field. -/
def genQuantity (seed size : Nat) : Quantity :=
  let field := pick seed 0 Field.gameLoop (Wire.fields.map (·.2))
  let most := min size ((upperBound field).getD 2097151)
  let whole := min most (pick seed 1 (draw seed 2 (most + 1))
    [draw seed 2 (most + 1), draw seed 2 (min most 1000 + 1), field.constant, field.constant + 1,
      field.constant - 1, field.constant * 3, most, 1, 0])
  let raw : Rat := if field.isPosition && whole < most then
    (whole : Rat) + mkRat (draw seed 3 4096) 4096 else (whole : Rat)
  (Wire.quantity field raw).getD ⟨.gameLoop, 0, by simp, by simp [Field.isPosition]; decide⟩

/-- `value` rounded down to 24 significant bits, and then `steps` steps of the last bit higher. -/
def withFloatPrecision (value : Rat) (steps : Int) : Rat :=
  if value.num = 0 then 0
  else
    let guess : Nat := 23 + value.den.log2 - value.num.toNat.log2
    let bits := if (value * (2 ^ guess : Nat)).floor < 2 ^ 23 then guess + 1 else guess
    mkRat ((value * (2 ^ bits : Nat)).floor + steps) (2 ^ bits)

/-- A quantity with one of the 32-bit floats that are right for it. -/
def genScaledQuantity (seed size : Nat) : ScaledQuantity :=
  let q := genQuantity (branch seed 0) size
  let near (steps : Int) := Wire.scaledQuantity q (withFloatPrecision q.exact steps)
  ((near (pick seed 1 0 [1, -1, 2])).orElse fun _ => near 0).getD ⟨q, scaled q, «R07-R2» q⟩

/-- Tags of different units. Their order differs from the order of the recycle counts, and some do
not fit in 31 bits. Now and then two units have the same index, and then either of them may have the
larger recycle count. -/
def genTags (seed count : Nat) : List Nat :=
  let offset := draw seed 0 16384
  let recycle (i : Nat) := draw seed (i + 1) 4
  (List.range count).map fun i =>
    let shared := i % 2 = 1 ∧ chance (branch seed (i + 1)) 0 2
    let slot := if shared then i - 1 else i
    let count := if shared then (recycle slot + 1 + draw (branch seed (i + 1)) 1 3) % 4 else recycle i
    (slot * 5437 + offset) % 16384 * 2 ^ 18 + count + 1

/-- At most `size` units, often close to the number of rows. -/
def genRoster (seed size : Nat) : Roster :=
  let count := min size (pick seed 0 (draw seed 1 (size + 1))
    [draw seed 1 (size + 1), draw seed 1 8, rowCount - 1, rowCount, rowCount + 1])
  let share := pick seed 2 3 [0, 1, 5, 7, 8]
  let units := (genTags (branch seed 3) count).zipIdx.map fun (tag, i) =>
    ListedUnit.mk tag (chance (branch seed 4) i share)
  (Wire.roster (pick seed 5 .ownUnits [.enemyUnits]) units).getD ⟨.ownUnits, [], by simp⟩

/-- Which of the observations before, at and after the loop agree with the tracker. -/
def genAgreement (seed : Nat) : List Bool :=
  pick seed 0 [true, true, true]
    [[true, true, true], [true, false, false], [false, true, false], [false, false, true],
      [false, false, false], [false, false, false]]

/-- What the three observations have where the tracker has `value`. -/
def genWholes (seed value : Nat) : List Nat :=
  let far := [(· + 1), (· - 1), (· + 7), fun _ => 0]
  (genAgreement (branch seed 0)).zipIdx.map fun (agrees, i) =>
    if agrees then value
    else
      let other := pick (branch seed 1) i (· + 1) far value
      if other = value then value + 1 else other

/-- What `near` and `far` add to a value stays within its tolerance or goes beyond it. -/
def genFractions (seed : Nat) (near far : List Rat) (value : Rat) : List Rat :=
  (genAgreement (branch seed 0)).zipIdx.map fun (agrees, i) =>
    value + if agrees then pick (branch seed 1) i 0 near else pick (branch seed 1) i 1 far

/-- The four sides in the order tracker, before, at and after. `placed` says for the tracker and for
the observations whether every unit has a position. -/
def genUnit (placed : Bool × Bool) (seed tag : Nat) : List (Option UnitValues) :=
  let whole (index : Nat) (first : Nat) (rest : List Nat) :=
    let value := pick (branch seed index) 0 first rest
    value :: genWholes (branch (branch seed index) 1) value
  let axis (index : Nat) :=
    let value : Rat := (10 + draw seed index 140 : Nat)
    value :: genFractions (branch seed index) [1 / 2, 1 / 4, -(1 / 2)]
      [-1, 2, 1 / 2 + 1 / 4096, -(1 / 2) - 1 / 4096] value
  let part (index : Nat) :=
    let value := mkRat (40 + draw seed index 100) 256
    value :: genFractions (branch seed index) [] [1 / 256, -(1 / 256), 1 / 8] value
  let kind := whole 0 48 [18, 21, 45, 84, 1910]
  let loopsSinceSeen := whole 1 0 [0, 1, 30]
  let x := axis 2
  let y := axis 3
  let completed := draw seed 4 2
  let isCompleted := completed :: (genAgreement (branch seed 5)).map fun agrees =>
    if agrees then completed else 1 - completed
  let start : Rat := mkRat (1200 + draw seed 6 1600) 4096
  let progress := start :: genFractions (branch seed 7) [49 / 4096, -(49 / 4096), 1 / 4096]
    [-(1 / 4), 50 / 4096, -(50 / 4096), 1 / 8] start
  let health := part 8
  let shield := part 9
  let energy := part 10
  let present := if chance seed 11 5 then [true, true, true, true]
    else (List.range 4).map fun side => chance (branch seed 12) side 4
  (List.range 4).map fun side =>
    let own := branch (branch seed 13) side
    if present.getD side true then
      some {
        tag
        kind := kind.getD side 0
        position :=
          if (if side = 0 then placed.1 else placed.2) || chance own 0 (if side = 0 then 4 else 7) then
            some (x.getD side 0, y.getD side 0)
          else none
        isCompleted := isCompleted.getD side 0 = 1
        buildProgress := progress.getD side 0
        vitals :=
          if chance own 1 (if side = 0 then 3 else 1) then none
          else some ⟨health.getD side 0, shield.getD side 0, energy.getD side 0⟩
        loopsSinceSeen := loopsSinceSeen.getD side 0 }
    else none

def side {α : Type} (index : Nat) (items : List (List (Option α))) : List α :=
  items.filterMap fun sides => (sides[index]?).join

/-- `count` different indexes below `bound`, or fewer. -/
def genIndexes (seed count bound : Nat) : List Nat :=
  ((List.range count).map fun i => draw seed i bound).eraseDups

/-- Values of the four sides at some indexes. Now and then the tracker has 0 there. -/
def genEntries (seed most : Nat) (indexes : List Nat) : List (Nat × List Nat) :=
  indexes.map fun index =>
    let part := branch seed index
    let value := draw part 0 (most + 1)
    (index, value :: (genWholes (branch part 1) value).map fun other => if other > most then 0 else other)

/-- Like `genEntries`, but often only the observations have the resource. -/
def genResources (seed : Nat) (indexes : List Nat) : List (Nat × List Nat) :=
  (genEntries seed 1 indexes).map fun (index, values) =>
    (index, if chance (branch seed index) 2 4 then [0, 1, 1, 1] else values)

/-- How well each side sees the cells: often all sides alike. -/
def genSight (seed : Nat) (indexes : List Nat) : List (Nat × List Nat) :=
  indexes.map fun index =>
    let part := branch seed index
    let alike := draw part 0 3
    (index, (List.range 4).map fun side => if chance part 1 5 then alike else draw part (side + 2) 3)

def entriesOf (side : Nat) (entries : List (Nat × List Nat)) : Sparse :=
  entries.filterMap fun (index, values) =>
    let value := values.getD side 0
    if value = 0 then none else some (index, value)

def genStats (seed : Nat) : List Stats :=
  let value (index bound : Nat) :=
    let start := draw seed index bound
    start :: genWholes (branch seed (index + 10)) start
  let minerals := value 0 3000
  let vespene := value 1 3000
  let supplyUsed := value 2 190
  let supplyCap := value 3 190
  let workerCount := value 4 90
  let mineralRate := value 5 3500
  let vespeneRate := value 6 1500
  (List.range 4).map fun side =>
    ⟨minerals.getD side 0, vespene.getD side 0, supplyUsed.getD side 0, supplyCap.getD side 0,
      workerCount.getD side 0, mineralRate.getD side 0, vespeneRate.getD side 0⟩

/-- At most `size` units in a list, and at most `size` values that are not 0 in each other list. Now
and then the tracker knows what no replay tells it, so that those values are compared as well, and an
observation lacks what the API always tells. -/
def genFeatures (seed size : Nat) : List Features :=
  let loop := draw seed 0 20000 + 1
  let loops := (if chance seed 1 6 then loop else loop + 2) :: [loop - 1, loop, loop + 1]
  let stats := genStats (branch seed 3)
  let race := draw seed 4 3 + 1
  let enemyRace := draw seed 5 3 + 1
  let placed := (chance seed 2 4, chance seed 6 4)
  let count := draw seed 7 (size + 1)
  let own := (genTags (branch seed 8) count).zipIdx.map fun (tag, i) =>
    genUnit placed (branch (branch seed 9) i) tag
  let enemies := (genTags (branch seed 10) (draw seed 11 (size + 1))).zipIdx.map
    fun (tag, i) => genUnit placed (branch (branch seed 12) i) tag
  let indexes (index bound : Nat) :=
    genIndexes (branch (branch seed index) 0) (draw seed (index + 1) (size + 1)) bound
  let entries (index bound most : Nat) := genEntries (branch seed index) most (indexes index bound)
  let inProgress := entries 20 196 4
  let finished := entries 22 88 1
  let ownLayer := entries 24 cellCount 5
  let enemyLayer := entries 26 cellCount 5
  let resources := genResources (branch seed 28) (indexes 28 cellCount)
  let sight := genSight (branch seed 30) (indexes 28 cellCount)
  (List.range 4).map fun s =>
    let isTracker := s = 0
    let vision := if isTracker then chance seed 35 3 else !chance (branch seed 36) s 1
    let orders := if isTracker then chance seed 37 3 else !chance (branch seed 38) s 1
    { gameLoop := loops.getD s 0
      stats := if chance (branch seed 31) s (if isTracker then 2 else 1) then none else stats[s]?
      ownRace := if chance (branch seed 32) s 7 then race else race % 3 + 1
      enemyRace :=
        if chance (branch seed 33) s 1 then 0
        else if chance (branch seed 34) s 6 then enemyRace else enemyRace % 3 + 1
      visionKnown := vision
      ordersKnown := orders
      ownUnits := side s own
      enemyUnits := if vision then side s enemies else []
      inProgress := (entriesOf s inProgress).filter fun entry =>
        orders || knownWithoutOrders.contains entry.1
      finished := entriesOf s finished
      ownLayer := entriesOf s ownLayer
      enemyLayer := if vision then entriesOf s enemyLayer else []
      resources := entriesOf s resources
      visibility := if vision then entriesOf s sight else [] }

def emptyFeatures : Features :=
  { gameLoop := 0, stats := none, ownRace := 1, enemyRace := 0, visionKnown := false,
    ordersKnown := false, ownUnits := [], enemyUnits := [], inProgress := [], finished := [],
    ownLayer := [], enemyLayer := [], resources := [], visibility := [] }

/-- Now and then the game has no loop before or after. -/
def genComparison (seed size : Nat) : Comparison :=
  let features := genFeatures (branch seed 0) size
  let at_ (index : Nat) := features[index]?
  ((do
    Wire.comparison (← at_ 0) (if chance seed 1 7 then at_ 1 else none) (← at_ 2)
      (if chance seed 2 7 then at_ 3 else none)) : Option Comparison).getD
    ⟨emptyFeatures, none, emptyFeatures, none, by decide⟩

/-- Numbers that never go down, each at most `step` more than the one before. -/
def genLoops (seed count step : Nat) : List Nat :=
  ((List.range count).foldl (fun (loop, loops) i =>
    let next := loop + draw seed i (step + 1)
    (next, next :: loops)) (draw seed count 4, [])).2.reverse

/-- At most `size` events, actions and samples each. Many samples lie one horizon before an action or
before the end, or share a loop with an event or an action. -/
def genRecording (seed size : Nat) : Recording :=
  let events := genLoops (branch seed 0) (draw seed 1 (size + 1)) 3
  let actions := (genLoops (branch seed 2) (draw seed 3 (size + 1)) 6).zipIdx.map fun (loop, i) =>
    Action.mk loop (draw (branch seed 4) i 197)
  let horizon := pick seed 5 (draw seed 6 8 + 1) [draw seed 6 8 + 1, 22]
  let last := max (events.getLastD 0) ((actions.map (·.loop)).getLastD 0) + draw seed 7 3 * 5
  let samples := (List.range (draw seed 8 (size + 1))).map fun i =>
    let part := branch (branch seed 9) i
    let action := (actions.map (·.loop)).getD (draw part 1 (max 1 actions.length)) 0
    let event := events.getD (draw part 1 (max 1 events.length)) 0
    pick part 0 action [action - horizon, action - horizon - 1, event, event - 1, last - horizon,
      last - horizon + 1, last - horizon - 1, draw part 1 (last + 1)]
  (Wire.recording events actions samples horizon last).getD
    ⟨[], [], [], 1, 0, .nil, .nil, by decide⟩

/-- At most `size` replays, some with the same number. No number has more than 64 bits. -/
def genCollection (seed size : Nat) : Collection :=
  let shares := pick seed 0 (8, 1, 1) [(80, 10, 10), (7, 2, 1), (1, 1, 1), (0, 1, 1), (1, 0, 2),
    (3, 2, 0), (0, 0, 1), (draw seed 1 9, draw seed 2 9, draw seed 3 9 + 1)]
  let numbers := (List.range (draw seed 4 (size + 1))).map fun i =>
    let part := branch (branch seed 5) i
    pick part 0 (branch part 1) [branch part 1, draw part 1 24, branch seed (draw part 1 4)]
  (Wire.collection shares.1 shares.2.1 shares.2.2 numbers).getD ⟨1, 0, 0, [], by decide⟩

end FeatureTransform.Generate
