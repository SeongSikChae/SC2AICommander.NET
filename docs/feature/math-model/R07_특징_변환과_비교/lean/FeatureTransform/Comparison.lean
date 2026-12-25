import FeatureTransform.Features

namespace FeatureTransform

def HasDistinctKeys (values : Sparse) (count : Nat) : Prop :=
  (values.map (·.1)).Nodup ∧ ∀ entry ∈ values, entry.1 < count

instance (values : Sparse) (count : Nat) : Decidable (HasDistinctKeys values count) := by
  unfold HasDistinctKeys; infer_instance

def cellCount : Nat := 6400

def Features.IsWellFormed (f : Features) : Prop :=
  (f.ownUnits.map (·.tag)).Nodup ∧ (f.enemyUnits.map (·.tag)).Nodup ∧
  HasDistinctKeys f.inProgress 196 ∧ HasDistinctKeys f.finished 88 ∧
  HasDistinctKeys f.ownLayer cellCount ∧ HasDistinctKeys f.enemyLayer cellCount ∧
  HasDistinctKeys f.resources cellCount ∧ HasDistinctKeys f.visibility cellCount

instance (f : Features) : Decidable f.IsWellFormed := by
  unfold Features.IsWellFormed; infer_instance

/-- The tracker side at a loop, and the observations of that loop and of the loops next to it as far
as the game has them. -/
structure Comparison where
  tracker : Features
  before : Option Features
  current : Features
  after : Option Features
  well_formed : tracker.IsWellFormed ∧ current.IsWellFormed ∧
    (∀ f ∈ before, f.IsWellFormed ∧ f.gameLoop + 1 = current.gameLoop) ∧
    ∀ f ∈ after, f.IsWellFormed ∧ f.gameLoop = current.gameLoop + 1

def Comparison.observations (c : Comparison) : List Features :=
  c.before.toList ++ c.current :: c.after.toList

/-- One value to compare, with both sides. -/
structure Reading where
  index : Nat
  tracker : Side
  observed : List Side

/-- The readings of one named value. -/
structure Group where
  name : String
  tolerance : Rat
  readings : List Reading

def Comparison.groupOf (c : Comparison) (name : String) (tolerance : Rat) (indexes : List Nat)
    (side : Features → Nat → Side) : Group :=
  ⟨name, tolerance, indexes.map fun i =>
    ⟨i, side c.tracker i, c.observations.map fun f => side f i⟩⟩

def Comparison.single (c : Comparison) (name : String) (side : Features → Side) : Group :=
  c.groupOf name 0 [0] fun f _ => side f

/-- Every tag that some side has, once. -/
def Comparison.tags (c : Comparison) (units : Features → List UnitValues) : List Nat :=
  ((c.tracker :: c.observations).flatMap fun f => (units f).map (·.tag)).eraseDups

def Comparison.resources (c : Comparison) : Group :=
  ⟨"maps.resources", 0, (List.range cellCount).map fun i =>
    ⟨i, c.tracker.resourceSide i, c.observations.map fun f => f.resourceSideAgainst c.tracker i⟩⟩

def Comparison.groups (c : Comparison) : List Group :=
  [c.single "gameLoop" fun f => .known f.gameLoop,
    c.single "minerals" (·.stat (·.minerals)),
    c.single "vespene" (·.stat (·.vespene)),
    c.single "supplyUsed" (·.stat (·.supplyUsed)),
    c.single "supplyCap" (·.stat (·.supplyCap)),
    c.single "workerCount" (·.stat (·.workerCount)),
    c.single "mineralRate" (·.stat (·.mineralRate)),
    c.single "vespeneRate" (·.stat (·.vespeneRate)),
    c.single "ownRace" fun f => .known f.ownRace,
    c.single "enemyRace" (·.enemyRaceSide)] ++
  (unitValues.map fun v =>
    c.groupOf ("ownUnits." ++ v.1) v.2.1 (c.tags (·.ownUnits)) fun f => unitSide f.ownUnits v.2.2) ++
  (unitValues.map fun v =>
    c.groupOf ("enemyUnits." ++ v.1) v.2.1 (c.tags (·.enemyUnits)) fun f => f.enemySide v.2.2) ++
  [c.groupOf "inProgress" 0 (List.range 196) Features.inProgressSide,
    c.groupOf "finished" 0 (List.range 88) fun f i => .known (f.finished.at i),
    c.groupOf "maps.ownUnits" 0 (List.range cellCount) Features.ownLayerSide,
    c.groupOf "maps.enemyUnits" 0 (List.range cellCount) Features.enemyLayerSide,
    c.resources,
    c.groupOf "maps.visibility" 0 (List.range cellCount) Features.visibilitySide]

/-- Whether two sides both lack the unit, or both know the value and lie close enough. -/
def Agrees (tolerance : Rat) : Side → Side → Prop
  | .absent, .absent => True
  | .absent, .unknown => False
  | .absent, .known _ => False
  | .unknown, .absent => False
  | .unknown, .unknown => False
  | .unknown, .known _ => False
  | .known _, .absent => False
  | .known _, .unknown => False
  | .known a, .known b => a - b ≤ tolerance ∧ b - a ≤ tolerance

instance (tolerance : Rat) (a b : Side) : Decidable (Agrees tolerance a b) := by
  cases a <;> cases b <;> unfold Agrees <;> infer_instance

def Side.IsUnknown : Side → Prop
  | .absent => False
  | .unknown => True
  | .known _ => False

instance (s : Side) : Decidable s.IsUnknown := by
  cases s <;> unfold Side.IsUnknown <;> infer_instance

def Reading.IsSame (r : Reading) (tolerance : Rat) : Prop :=
  ∃ s ∈ r.observed, Agrees tolerance r.tracker s

instance (r : Reading) (tolerance : Rat) : Decidable (r.IsSame tolerance) := by
  unfold Reading.IsSame; infer_instance

def Reading.IsNotCompared (r : Reading) (tolerance : Rat) : Prop :=
  ¬r.IsSame tolerance ∧ (r.tracker.IsUnknown ∨ ∃ s ∈ r.observed, s.IsUnknown)

instance (r : Reading) (tolerance : Rat) : Decidable (r.IsNotCompared tolerance) := by
  unfold Reading.IsNotCompared; infer_instance

def Reading.IsDifferent (r : Reading) (tolerance : Rat) : Prop :=
  ¬r.IsSame tolerance ∧ ¬r.tracker.IsUnknown ∧ ∀ s ∈ r.observed, ¬s.IsUnknown

instance (r : Reading) (tolerance : Rat) : Decidable (r.IsDifferent tolerance) := by
  unfold Reading.IsDifferent; infer_instance

/-- How many readings of one named value came out each way. -/
structure Tally where
  name : String
  same : Nat
  different : Nat
  notCompared : Nat
  deriving DecidableEq

structure Report where
  tallies : List Tally
  differences : List (String × Nat)

def IsReport (c : Comparison) (out : Report) : Prop :=
  out.tallies = (c.groups.map fun g =>
    ⟨g.name, g.readings.countP (·.IsSame g.tolerance), g.readings.countP (·.IsDifferent g.tolerance),
      g.readings.countP (·.IsNotCompared g.tolerance)⟩) ∧
  out.differences.Perm (c.groups.flatMap fun g =>
    (g.readings.filter (·.IsDifferent g.tolerance)).map fun r => (g.name, r.index))

instance (c : Comparison) (out : Report) : Decidable (IsReport c out) := by
  unfold IsReport; infer_instance

inductive Verdict where
  | same | different | notCompared

def Reading.verdict (r : Reading) (tolerance : Rat) : Verdict :=
  if r.observed.any fun s => Agrees tolerance r.tracker s then .same
  else if r.tracker.IsUnknown then .notCompared
  else if r.observed.any fun s => s.IsUnknown then .notCompared
  else .different

def Tally.add (t : Tally) : Verdict → Tally
  | .same => { t with same := t.same + 1 }
  | .different => { t with different := t.different + 1 }
  | .notCompared => { t with notCompared := t.notCompared + 1 }

def Verdict.isDifferent : Verdict → Bool
  | .same => false
  | .different => true
  | .notCompared => false

def Group.tally (g : Group) : Tally :=
  g.readings.foldl (fun t r => t.add (r.verdict g.tolerance)) ⟨g.name, 0, 0, 0⟩

def Group.differences (g : Group) : List (String × Nat) :=
  g.readings.filterMap fun r =>
    if (r.verdict g.tolerance).isDifferent then some (g.name, r.index) else none

def report (c : Comparison) : Report :=
  ⟨c.groups.map Group.tally, c.groups.flatMap Group.differences⟩

theorem verdict_cases (r : Reading) (tolerance : Rat) :
    (r.IsSame tolerance ∧ ¬r.IsDifferent tolerance ∧ ¬r.IsNotCompared tolerance ∧
      r.verdict tolerance = .same) ∨
    (¬r.IsSame tolerance ∧ r.IsDifferent tolerance ∧ ¬r.IsNotCompared tolerance ∧
      r.verdict tolerance = .different) ∨
    (¬r.IsSame tolerance ∧ ¬r.IsDifferent tolerance ∧ r.IsNotCompared tolerance ∧
      r.verdict tolerance = .notCompared) := by
  have any_same : (r.observed.any fun s => Agrees tolerance r.tracker s) = true ↔
      r.IsSame tolerance := by simp [Reading.IsSame]
  have any_unknown : (r.observed.any fun s => s.IsUnknown) = true ↔
      ∃ s ∈ r.observed, s.IsUnknown := by simp
  unfold Reading.verdict
  by_cases same : r.IsSame tolerance
  · left
    exact ⟨same, fun h => h.1 same, fun h => h.1 same, by rw [ite_eq_left (any_same.mpr same)]⟩
  · right
    rw [ite_eq_right (mt any_same.mp same)]
    by_cases tracker : r.tracker.IsUnknown
    · right
      exact ⟨same, fun h => h.2.1 tracker, ⟨same, .inl tracker⟩, by rw [ite_eq_left tracker]⟩
    · rw [ite_eq_right tracker]
      by_cases observed : ∃ s ∈ r.observed, s.IsUnknown
      · right
        exact ⟨same, fun h => observed.elim fun s hs => h.2.2 s hs.1 hs.2, ⟨same, .inr observed⟩,
          by rw [ite_eq_left (any_unknown.mpr observed)]⟩
      · left
        exact ⟨same, ⟨same, tracker, fun s hs hu => observed ⟨s, hs, hu⟩⟩,
          fun h => h.2.elim tracker observed, by rw [ite_eq_right (mt any_unknown.mp observed)]⟩

theorem foldl_tally (readings : List Reading) (tolerance : Rat) (start : Tally) :
    readings.foldl (fun t r => t.add (r.verdict tolerance)) start =
      ⟨start.name, start.same + readings.countP (·.IsSame tolerance),
        start.different + readings.countP (·.IsDifferent tolerance),
        start.notCompared + readings.countP (·.IsNotCompared tolerance)⟩ := by
  induction readings generalizing start with
  | nil => simp
  | cons r rest ih =>
    rw [List.foldl_cons, ih]
    rcases verdict_cases r tolerance with ⟨a, b, d, v⟩ | ⟨a, b, d, v⟩ | ⟨a, b, d, v⟩ <;>
      simp [v, Tally.add, a, b, d, Nat.add_assoc, Nat.add_comm 1]

theorem isDifferent_same : Verdict.same.isDifferent = false := rfl

theorem isDifferent_different : Verdict.different.isDifferent = true := rfl

theorem isDifferent_notCompared : Verdict.notCompared.isDifferent = false := rfl

theorem differences_eq (g : Group) :
    g.differences = (g.readings.filter (·.IsDifferent g.tolerance)).map fun r => (g.name, r.index) := by
  unfold Group.differences
  induction g.readings with
  | nil => rfl
  | cons r rest ih =>
    rcases verdict_cases r g.tolerance with ⟨_, b, _, v⟩ | ⟨_, b, _, v⟩ | ⟨_, b, _, v⟩ <;>
      simp [v, b, isDifferent_same, isDifferent_different, isDifferent_notCompared, ih]

end FeatureTransform

open FeatureTransform in
theorem «R07-R5» : ∀ c : Comparison, IsReport c (report c) := by
  intro c
  constructor
  · apply List.map_congr_left
    intro g _
    simp [Group.tally, foldl_tally]
  · have : Group.differences = fun g : Group =>
        (g.readings.filter (·.IsDifferent g.tolerance)).map fun r => (g.name, r.index) :=
      funext differences_eq
    unfold report
    rw [this]
