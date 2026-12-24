import BuildingPlacement.Basic

namespace BuildingPlacement

/-- The center of a town hall in half cells. -/
structure TownHall where
  x : Int
  y : Int
  aligned : x % 2 = 1 ∧ y % 2 = 1
deriving DecidableEq

def TownHall.footprint (t : TownHall) : Footprint :=
  ⟨t.x, t.y, 5, by decide, by have := t.aligned; omega⟩

inductive ResourceKind where
  | mineral
  | geyser

/-- The cells a resource takes up. -/
def ResourceKind.width : ResourceKind → Nat
  | .mineral => 2
  | .geyser => 3

def ResourceKind.height : ResourceKind → Nat
  | .mineral => 1
  | .geyser => 3

/-- The center is in half cells. -/
structure Resource where
  kind : ResourceKind
  x : Int
  y : Int
  aligned : (x - kind.width) % 2 = 0 ∧ (y - kind.height) % 2 = 0

/-- Free columns (rows) between a town hall and a resource `size` cells wide (high) whose centers are
`offset` half cells apart; negative when they share some. -/
def freeBetween (offset : Int) (size : Nat) : Int := (offset.natAbs - (5 + size : Nat)) / 2

/-- Free columns and rows with which a town hall may stand diagonally from the resource although both are
fewer than three. -/
def ResourceKind.diagonals : ResourceKind → List (Int × Int)
  | .mineral => [(2, 2)]
  | .geyser => [(2, 2), (2, 1), (1, 2)]

def TownHall.TooClose (t : TownHall) (r : Resource) : Prop :=
  let columns := freeBetween (t.x - r.x) r.kind.width
  let rows := freeBetween (t.y - r.y) r.kind.height
  columns < 3 ∧ rows < 3 ∧ (columns, rows) ∉ r.kind.diagonals

instance (t : TownHall) (r : Resource) : Decidable (t.TooClose r) := by
  unfold TownHall.TooClose; infer_instance

structure TownHallSite where
  townHall : TownHall
  resources : List Resource

def IsClear (s : TownHallSite) (out : Bool) : Prop := out = true ↔ ∀ r ∈ s.resources, ¬ s.townHall.TooClose r

instance (s : TownHallSite) (out : Bool) : Decidable (IsClear s out) := by unfold IsClear; infer_instance

/-- `TooClose` in terms of how far the centers are apart. -/
def TownHall.blockedBy (t : TownHall) (r : Resource) : Bool :=
  let dx := (t.x - r.x).natAbs
  let dy := (t.y - r.y).natAbs
  match r.kind with
  | .mineral => decide (dx ≤ 11 ∧ dy ≤ 10 ∧ dx + dy < 21)
  | .geyser => decide (dx ≤ 12 ∧ dy ≤ 12 ∧ dx + dy < 22)

theorem blockedBy_iff (t : TownHall) (r : Resource) : t.blockedBy r = true ↔ t.TooClose r := by
  have townAligned := t.aligned
  have aligned := r.aligned
  obtain ⟨kind, x, y, _⟩ := r
  cases kind <;>
    simp only [TownHall.blockedBy, TownHall.TooClose, freeBetween, ResourceKind.width, ResourceKind.height,
      ResourceKind.diagonals, decide_eq_true_eq, List.mem_cons, List.not_mem_nil, or_false,
      Prod.mk.injEq] at aligned ⊢ <;> omega

def isClear (s : TownHallSite) : Bool := s.resources.all fun r => !s.townHall.blockedBy r

end BuildingPlacement

open BuildingPlacement in
theorem «R04-R5» : ∀ s : TownHallSite, IsClear s (isClear s) := by
  intro s
  simp only [IsClear, isClear, List.all_eq_true, Bool.not_eq_true', ← blockedBy_iff, Bool.not_eq_true]
