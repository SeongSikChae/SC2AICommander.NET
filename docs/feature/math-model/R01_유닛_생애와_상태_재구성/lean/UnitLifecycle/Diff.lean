import UnitLifecycle.Basic

namespace UnitLifecycle

structure Moments where
  before : State
  after : State

/-- Tags, each list in increasing order. -/
structure Diff where
  created : List Nat
  died : List Nat
  completed : List Nat
  deriving DecidableEq

def State.Has (s : State) (tag : Nat) : Prop := ∃ u ∈ s.units, u.tag = tag

def State.HasComplete (s : State) (tag : Nat) : Prop :=
  ∃ u ∈ s.units, u.tag = tag ∧ u.complete = true

instance (s : State) (tag : Nat) : Decidable (s.Has tag) := by unfold State.Has; infer_instance

instance (s : State) (tag : Nat) : Decidable (s.HasComplete tag) := by
  unfold State.HasComplete; infer_instance

/-- `tags` lists, in increasing order, exactly the tags of `s` that satisfy `p`. -/
def Lists (s : State) (p : Nat → Prop) (tags : List Nat) : Prop :=
  Ascending tags ∧ (∀ t ∈ tags, s.Has t ∧ p t) ∧ (∀ u ∈ s.units, p u.tag → u.tag ∈ tags)

instance (s : State) (p : Nat → Prop) [DecidablePred p] (tags : List Nat) :
    Decidable (Lists s p tags) := by unfold Lists; infer_instance

def IsDiff (m : Moments) (out : Diff) : Prop :=
  Lists m.after (fun t => ¬ m.before.Has t) out.created ∧
  Lists m.before (fun t => ¬ m.after.Has t) out.died ∧
  Lists m.after (fun t => m.after.HasComplete t ∧ ¬ m.before.HasComplete t) out.completed

instance (m : Moments) (out : Diff) : Decidable (IsDiff m out) := by
  unfold IsDiff; infer_instance

def tagsWhere (s : State) (p : LiveUnit → Bool) : List Nat := (s.units.filter p).map (·.tag)

def diff (m : Moments) : Diff where
  created := tagsWhere m.after fun u => !m.before.units.any (·.tag == u.tag)
  died := tagsWhere m.before fun u => !m.after.units.any (·.tag == u.tag)
  completed := tagsWhere m.after fun u =>
    u.complete && !m.before.units.any fun v => v.tag == u.tag && v.complete

theorem ascending_tagsWhere (s : State) (p : LiveUnit → Bool) : Ascending (tagsWhere s p) := by
  have h := s.ascending
  rw [Ascending, List.pairwise_map] at h
  rw [Ascending, tagsWhere, List.pairwise_map]
  exact h.filter _

theorem lists_tagsWhere (s : State) (p : Nat → Prop) (f : LiveUnit → Bool)
    (h : ∀ u ∈ s.units, f u = true ↔ p u.tag) : Lists s p (tagsWhere s f) := by
  refine ⟨ascending_tagsWhere s f, fun t ht => ?_, fun u hu hp => ?_⟩
  · obtain ⟨u, hu, rfl⟩ := List.mem_map.mp ht
    obtain ⟨hu, hf⟩ := List.mem_filter.mp hu
    exact ⟨⟨u, hu, rfl⟩, (h u hu).mp hf⟩
  · exact List.mem_map_of_mem (List.mem_filter.mpr ⟨hu, (h u hu).mpr hp⟩)

theorem eq_of_tag_eq (s : State) (u v : LiveUnit) (hu : u ∈ s.units) (hv : v ∈ s.units)
    (h : u.tag = v.tag) : u = v := by
  have hs := s.ascending
  rw [Ascending, List.pairwise_map] at hs
  generalize s.units = units at hu hv hs
  induction units with
  | nil => simp at hu
  | cons w rest ih =>
    rw [List.pairwise_cons] at hs
    rcases List.mem_cons.mp hu with hu | hu <;> rcases List.mem_cons.mp hv with hv | hv
    · rw [hu, hv]
    · have := hs.1 v hv; subst hu; omega
    · have := hs.1 u hu; subst hv; omega
    · exact ih hu hv hs.2

theorem hasComplete_iff (s : State) (u : LiveUnit) (hu : u ∈ s.units) :
    s.HasComplete u.tag ↔ u.complete = true := by
  constructor
  · rintro ⟨v, hv, ht, hc⟩
    rwa [eq_of_tag_eq s u v hu hv ht.symm]
  · exact fun h => ⟨u, hu, rfl, h⟩

end UnitLifecycle

open UnitLifecycle in
theorem «R01-R4» : ∀ m : Moments, IsDiff m (diff m) := by
  intro m
  refine ⟨lists_tagsWhere _ _ _ ?_, lists_tagsWhere _ _ _ ?_, lists_tagsWhere _ _ _ ?_⟩
  · intro u _; simp [State.Has]
  · intro u _; simp [State.Has]
  · intro u hu
    rw [hasComplete_iff m.after u hu]
    simp [State.HasComplete]
