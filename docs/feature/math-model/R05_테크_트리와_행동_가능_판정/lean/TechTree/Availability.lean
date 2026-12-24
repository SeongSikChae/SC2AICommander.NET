import TechTree.Catalog

namespace TechTree

inductive AddOn where
  | absent
  | techLab
  | reactor

inductive Activity where
  | idle
  | queued
  | changing

def AddOn.isAbsent : AddOn → Bool
  | .absent => true
  | .techLab => false
  | .reactor => false

def AddOn.isTechLab : AddOn → Bool
  | .absent => false
  | .techLab => true
  | .reactor => false

def Activity.isIdle : Activity → Bool
  | .idle => true
  | .queued => false
  | .changing => false

def Activity.isChanging : Activity → Bool
  | .idle => false
  | .queued => false
  | .changing => true

/-- One of the player's own units or structures. -/
structure OwnedUnit where
  tag : Nat
  kind : Nat
  completed : Bool
  powered : Bool
  addOn : AddOn
  activity : Activity

structure Situation where
  target : Target
  units : List OwnedUnit
  finished : List Nat
  underway : List Target
  distinct : (units.map (·.tag)).Nodup

/-- Whether a structure of the kind counts as the needed one. -/
def Fills (kind needed : Nat) : Prop := kind = needed ∨ (kind, needed) ∈ substitutes

instance (kind needed : Nat) : Decidable (Fills kind needed) := by unfold Fills; infer_instance

def Situation.Has (s : Situation) (needed : Nat) : Prop :=
  ∃ u ∈ s.units, u.completed = true ∧ Fills u.kind needed

instance (s : Situation) (needed : Nat) : Decidable (s.Has needed) := by unfold Situation.Has; infer_instance

/-- Whether the target is already there: the research done, or a unit of the kind alive. -/
def Situation.Exists (s : Situation) : Target → Prop
  | .unit id => ∃ u ∈ s.units, u.kind = id
  | .upgrade id => id ∈ s.finished

instance (s : Situation) : (t : Target) → Decidable (s.Exists t)
  | .unit id => inferInstanceAs (Decidable (∃ u ∈ s.units, u.kind = id))
  | .upgrade id => inferInstanceAs (Decidable (id ∈ s.finished))

/-- What the method asks of the unit that takes the order. -/
def OwnedUnit.Suits (u : OwnedUnit) (m : Method) : Prop :=
  u.kind = m.source ∧ u.completed = true ∧ u.powered = true ∧ u.activity.isChanging = false ∧
    (m.emptyQueue = true → u.activity.isIdle = true) ∧ (m.techLab = true → u.addOn.isTechLab = true) ∧
    (m.noAddOn = true → u.addOn.isAbsent = true)

instance (u : OwnedUnit) (m : Method) : Decidable (u.Suits m) := by unfold OwnedUnit.Suits; infer_instance

/-- What the method asks of everything else the player has. -/
def Situation.Meets (s : Situation) (m : Method) : Prop :=
  (∀ needed ∈ m.building, s.Has needed) ∧ (∀ needed ∈ m.upgrade, needed ∈ s.finished) ∧
    (m.unique = true → ¬ s.Exists s.target ∧ s.target ∉ s.underway)

instance (s : Situation) (m : Method) : Decidable (s.Meets m) := by unfold Situation.Meets; infer_instance

def CanTake (s : Situation) (u : OwnedUnit) : Prop :=
  ∃ row ∈ catalog, row.1 = s.target ∧ u.Suits row.2 ∧ s.Meets row.2

instance (s : Situation) (u : OwnedUnit) : Decidable (CanTake s u) := by unfold CanTake; infer_instance

/-- `out` lists the tags of the units that can take the order, each once, in any order. -/
def AreTakers (s : Situation) (out : List Nat) : Prop :=
  out.Nodup ∧ ∀ tag, tag ∈ out ↔ ∃ u ∈ s.units, u.tag = tag ∧ CanTake s u

def takers (s : Situation) : List Nat := (s.units.filter fun u => CanTake s u).map (·.tag)

theorem mem_takers (s : Situation) (tag : Nat) : tag ∈ takers s ↔ ∃ u ∈ s.units, u.tag = tag ∧ CanTake s u := by
  simp only [takers, List.mem_map, List.mem_filter, decide_eq_true_eq]
  constructor
  · rintro ⟨u, ⟨member, can⟩, same⟩; exact ⟨u, member, same, can⟩
  · rintro ⟨u, member, same, can⟩; exact ⟨u, ⟨member, can⟩, same⟩

theorem nodup_takers (s : Situation) : (takers s).Nodup :=
  List.Pairwise.sublist (List.filter_sublist.map _) s.distinct

theorem areTakers_iff (s : Situation) (out : List Nat) : out.Perm (takers s) ↔ AreTakers s out := by
  constructor
  · intro same
    exact ⟨same.nodup_iff.mpr (nodup_takers s), fun tag => same.mem_iff.trans (mem_takers s tag)⟩
  · rintro ⟨nodup, same⟩
    exact (List.perm_ext_iff_of_nodup nodup (nodup_takers s)).mpr fun tag => (same tag).trans (mem_takers s tag).symm

instance (s : Situation) (out : List Nat) : Decidable (AreTakers s out) := decidable_of_iff _ (areTakers_iff s out)

end TechTree

open TechTree in
theorem «R05-R2» : ∀ s : Situation, AreTakers s (takers s) := fun s => ⟨nodup_takers s, mem_takers s⟩
