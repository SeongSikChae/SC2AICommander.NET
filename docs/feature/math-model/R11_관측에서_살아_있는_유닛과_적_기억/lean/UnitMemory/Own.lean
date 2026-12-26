import UnitMemory.Basic

namespace UnitMemory

def Sighting.live (v : Sighting) : LiveUnit := ⟨v.tag, v.type, v.owner, v.complete⟩

/-- `out` holds the own units that are shown and those remembered ones that are not shown, except the dead. -/
def IsOwn (s : Step) (out : List LiveUnit) : Prop :=
  Ascending (out.map (·.tag)) ∧
  (∀ u ∈ out, ¬ s.Dead u.tag ∧
    ((∃ v ∈ s.sightings.shown, v.side = .own ∧ u = v.live) ∨ (¬ s.Shown u.tag ∧ u ∈ s.memory.own))) ∧
  (∀ v ∈ s.sightings.shown, v.side = .own → ¬ s.Dead v.tag → v.live ∈ out) ∧
  (∀ u ∈ s.memory.own, s.Unseen u.tag → u ∈ out)

instance (s : Step) (out : List LiveUnit) : Decidable (IsOwn s out) := by unfold IsOwn; infer_instance

def ownUnits (s : Step) : List LiveUnit :=
  collect (·.tag)
    (s.memory.own.filter (fun u => decide (s.Unseen u.tag)) ++
      (s.sightings.shown.filter fun v => decide (v.side = .own ∧ ¬ s.Dead v.tag)).map Sighting.live)

theorem mem_ownParts (s : Step) (u : LiveUnit) :
    u ∈ s.memory.own.filter (fun u => decide (s.Unseen u.tag)) ++
      (s.sightings.shown.filter fun v => decide (v.side = .own ∧ ¬ s.Dead v.tag)).map Sighting.live ↔
    (u ∈ s.memory.own ∧ s.Unseen u.tag) ∨
      ∃ v ∈ s.sightings.shown, (v.side = .own ∧ ¬ s.Dead v.tag) ∧ v.live = u := by
  simp only [List.mem_append, List.mem_filter, List.mem_map, decide_eq_true_eq, and_assoc]

theorem distinct_ownParts (s : Step) :
    ∀ a ∈ s.memory.own.filter (fun u => decide (s.Unseen u.tag)) ++
      (s.sightings.shown.filter fun v => decide (v.side = .own ∧ ¬ s.Dead v.tag)).map Sighting.live,
    ∀ b ∈ s.memory.own.filter (fun u => decide (s.Unseen u.tag)) ++
      (s.sightings.shown.filter fun v => decide (v.side = .own ∧ ¬ s.Dead v.tag)).map Sighting.live,
    a.tag = b.tag → a = b := by
  intro a ha b hb same
  rcases (mem_ownParts s a).mp ha with ⟨ha, unseen⟩ | ⟨v, hv, _, rfl⟩ <;>
    rcases (mem_ownParts s b).mp hb with ⟨hb, unseen'⟩ | ⟨w, hw, _, rfl⟩
  · exact eq_of_key_eq _ _ s.valid.1.1.distinct a b ha hb same
  · exact absurd ⟨w, hw, same.symm⟩ unseen.2
  · exact absurd ⟨v, hv, same⟩ unseen'.2
  · rw [eq_of_key_eq _ _ s.valid.2.1.2.1.distinct v w hv hw same]

end UnitMemory

open UnitMemory in
theorem «R11-R2» : ∀ s : Step, IsOwn s (ownUnits s) := by
  intro s
  refine ⟨ascending_collect _ _, fun u hu => ?_, fun v hv own alive => ?_, fun u hu unseen => ?_⟩
  · rcases (mem_ownParts s u).mp (mem_of_mem_collect _ _ _ hu) with ⟨hu, unseen⟩ | ⟨v, hv, ⟨own, alive⟩, rfl⟩
    · exact ⟨unseen.1, .inr ⟨unseen.2, hu⟩⟩
    · exact ⟨alive, .inl ⟨v, hv, own, rfl⟩⟩
  · exact mem_collect _ _ (distinct_ownParts s) _ ((mem_ownParts s _).mpr (.inr ⟨v, hv, ⟨own, alive⟩, rfl⟩))
  · exact mem_collect _ _ (distinct_ownParts s) _ ((mem_ownParts s _).mpr (.inl ⟨hu, unseen⟩))
