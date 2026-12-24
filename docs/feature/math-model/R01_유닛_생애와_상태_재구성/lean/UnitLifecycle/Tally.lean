import UnitLifecycle.Basic

namespace UnitLifecycle

/-- How many units of one owner and type are complete, or are still under construction. -/
structure Tally where
  owner : Nat
  type : Nat
  complete : Bool
  count : Nat
  deriving DecidableEq

abbrev Kind := Nat × Nat × Bool

def LiveUnit.kind (u : LiveUnit) : Kind := (u.owner, u.type, u.complete)

def Tally.kind (r : Tally) : Kind := (r.owner, r.type, r.complete)

def countOf (s : State) (k : Kind) : Nat := (s.units.filter (·.kind = k)).length

/-- One tally for each kind that occurs in the state, in any order, with its number of units. -/
def IsTally (s : State) (out : List Tally) : Prop :=
  (out.map (·.kind)).Nodup ∧
  (∀ r ∈ out, r.kind ∈ s.units.map (·.kind) ∧ r.count = countOf s r.kind) ∧
  (∀ u ∈ s.units, u.kind ∈ out.map (·.kind))

instance (s : State) (out : List Tally) : Decidable (IsTally s out) := by
  unfold IsTally; infer_instance

def distinct : List Kind → List Kind
  | [] => []
  | k :: rest => if k ∈ distinct rest then distinct rest else k :: distinct rest

def tally (s : State) : List Tally :=
  (distinct (s.units.map (·.kind))).map fun k => ⟨k.1, k.2.1, k.2.2, countOf s k⟩

theorem mem_distinct (ks : List Kind) (k : Kind) : k ∈ distinct ks ↔ k ∈ ks := by
  induction ks with
  | nil => simp [distinct]
  | cons a rest ih =>
    unfold distinct
    split
    · rename_i h
      rw [ih, List.mem_cons]
      constructor
      · exact Or.inr
      · rintro (rfl | h')
        · exact ih.mp h
        · exact h'
    · simp [ih]

theorem nodup_distinct (ks : List Kind) : (distinct ks).Nodup := by
  induction ks with
  | nil => simp [distinct]
  | cons a rest ih =>
    unfold distinct
    split
    · exact ih
    · rename_i h
      exact List.nodup_cons.mpr ⟨h, ih⟩

theorem kinds_tally (s : State) : (tally s).map (·.kind) = distinct (s.units.map (·.kind)) := by
  simp [tally, Function.comp_def, Tally.kind]

end UnitLifecycle

open UnitLifecycle in
theorem «R01-R2» : ∀ s : State, IsTally s (tally s) := by
  intro s
  refine ⟨?_, fun r hr => ⟨?_, ?_⟩, fun u hu => ?_⟩
  · rw [kinds_tally]; exact nodup_distinct _
  · rw [← mem_distinct, ← kinds_tally]; exact List.mem_map_of_mem hr
  · obtain ⟨k, _, rfl⟩ := List.mem_map.mp hr
    rfl
  · rw [kinds_tally, mem_distinct]; exact List.mem_map_of_mem hu
