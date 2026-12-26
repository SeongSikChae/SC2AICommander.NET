import UnitMemory.Snapshots

namespace UnitMemory

/-- The memory of a unit that is shown now. -/
def Sighting.remember (v : Sighting) (loop : Nat) : Remembered :=
  ⟨v.tag, v.side, v.type, v.owner, v.complete, v.x, v.y, loop, .unchecked⟩

/-- The cell that holds the unit's last place is in view. -/
def Step.InView (s : Step) (r : Remembered) : Prop :=
  ∃ c ∈ s.visible, (c.1 : Int) = r.x.floor ∧ (c.2 : Int) = r.y.floor

instance (s : Step) (r : Remembered) : Decidable (s.InView r) := by unfold Step.InView; infer_instance

def Step.HasSnapshot (s : Step) (r : Remembered) : Prop := ∃ q ∈ s.sightings.snapshots, s.StandsFor q r

instance (s : Step) (r : Remembered) : Decidable (s.HasSnapshot r) := by
  unfold Step.HasSnapshot; infer_instance

/-- The unit leaves memory once its snapshot is gone. An enemy stays, because it may have moved or burrowed. -/
def Remembered.GoesWithSnapshot (r : Remembered) : Prop := r.place = .snapshot ∧ r.side = .neutral

instance (r : Remembered) : Decidable r.GoesWithSnapshot := by unfold Remembered.GoesWithSnapshot; infer_instance

/-- `u` is what stays in memory of the unit `r`, which is neither shown nor dead. -/
def Step.Keeps (s : Step) (r u : Remembered) : Prop :=
  (∃ q ∈ s.sightings.snapshots, s.StandsFor q r ∧ u = { r with type := q.type, complete := q.complete, place := .snapshot }) ∨
  (¬ s.HasSnapshot r ∧ ¬ r.GoesWithSnapshot ∧
    (((r.place = .snapshot ∨ s.InView r) ∧ u = { r with place := .empty }) ∨
     (r.place ≠ .snapshot ∧ ¬ s.InView r ∧ u = r)))

instance (s : Step) (r u : Remembered) : Decidable (s.Keeps r u) := by unfold Step.Keeps; infer_instance

def IsOthers (s : Step) (out : List Remembered) : Prop :=
  Ascending (out.map (·.tag)) ∧
  (∀ u ∈ out, ¬ s.Dead u.tag ∧
    ((∃ v ∈ s.sightings.shown, v.side ≠ .own ∧ u = v.remember s.loop) ∨
     (¬ s.Shown u.tag ∧ ∃ r ∈ s.memory.others, r.tag = u.tag ∧ s.Keeps r u))) ∧
  (∀ v ∈ s.sightings.shown, v.side ≠ .own → ¬ s.Dead v.tag → v.remember s.loop ∈ out) ∧
  (∀ r ∈ s.memory.others, s.Unseen r.tag → (s.HasSnapshot r ∨ ¬ r.GoesWithSnapshot) → ∃ u ∈ out, u.tag = r.tag)

instance (s : Step) (out : List Remembered) : Decidable (IsOthers s out) := by unfold IsOthers; infer_instance

def Step.keep (s : Step) (r : Remembered) : Option Remembered :=
  match s.snapshotOf r with
  | some q => some { r with type := q.type, complete := q.complete, place := .snapshot }
  | none =>
    if r.GoesWithSnapshot then none
    else if r.place = .snapshot ∨ s.InView r then some { r with place := .empty }
    else some r

def otherUnits (s : Step) : List Remembered :=
  collect (·.tag)
    ((s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.keep ++
      (s.sightings.shown.filter fun v => decide (v.side ≠ .own ∧ ¬ s.Dead v.tag)).map (·.remember s.loop))

theorem keep_some (s : Step) (r u : Remembered) (h : s.keep r = some u) : s.Keeps r u := by
  unfold Step.keep at h
  split at h
  · rename_i q found
    obtain ⟨hq, stands⟩ := (snapshotOf_some s r q).mp found
    exact .inl ⟨q, hq, stands, (Option.some.inj h).symm⟩
  · rename_i none
    have absent : ¬ s.HasSnapshot r := fun ⟨q, hq, stands⟩ => (snapshotOf_none s r).mp none q hq stands
    split at h
    · simp at h
    · rename_i stays
      split at h
      · rename_i view; exact .inr ⟨absent, stays, .inl ⟨view, (Option.some.inj h).symm⟩⟩
      · rename_i other
        exact .inr ⟨absent, stays, .inr ⟨(other <| .inl ·), (other <| .inr ·), (Option.some.inj h).symm⟩⟩

theorem tag_of_keeps (s : Step) (r u : Remembered) (h : s.Keeps r u) : u.tag = r.tag := by
  rcases h with ⟨_, _, _, rfl⟩ | ⟨_, _, ⟨_, rfl⟩ | ⟨_, _, rfl⟩⟩ <;> rfl

theorem exists_keep (s : Step) (r : Remembered) (h : s.HasSnapshot r ∨ ¬ r.GoesWithSnapshot) :
    ∃ u, s.keep r = some u := by
  unfold Step.keep
  cases found : s.snapshotOf r with
  | some q => exact ⟨_, rfl⟩
  | none =>
    have absent : ¬ s.HasSnapshot r := fun ⟨q, hq, stands⟩ => (snapshotOf_none s r).mp found q hq stands
    have stays := h.resolve_left absent
    dsimp only
    rw [ite_eq_right stays]
    split <;> exact ⟨_, rfl⟩

theorem mem_otherParts (s : Step) (u : Remembered) :
    u ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.keep ++
      (s.sightings.shown.filter fun v => decide (v.side ≠ .own ∧ ¬ s.Dead v.tag)).map (·.remember s.loop) ↔
    (∃ r ∈ s.memory.others, s.Unseen r.tag ∧ s.keep r = some u) ∨
      ∃ v ∈ s.sightings.shown, (v.side ≠ .own ∧ ¬ s.Dead v.tag) ∧ v.remember s.loop = u := by
  simp only [List.mem_append, List.mem_filter, List.mem_filterMap, List.mem_map, decide_eq_true_eq, and_assoc]

theorem distinct_otherParts (s : Step) :
    ∀ a ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.keep ++
      (s.sightings.shown.filter fun v => decide (v.side ≠ .own ∧ ¬ s.Dead v.tag)).map (·.remember s.loop),
    ∀ b ∈ (s.memory.others.filter fun r => decide (s.Unseen r.tag)).filterMap s.keep ++
      (s.sightings.shown.filter fun v => decide (v.side ≠ .own ∧ ¬ s.Dead v.tag)).map (·.remember s.loop),
    a.tag = b.tag → a = b := by
  intro a ha b hb same
  rcases (mem_otherParts s a).mp ha with ⟨r, hr, unseen, kept⟩ | ⟨v, hv, _, rfl⟩ <;>
    rcases (mem_otherParts s b).mp hb with ⟨r', hr', unseen', kept'⟩ | ⟨w, hw, _, rfl⟩
  · have ta := tag_of_keeps s r a (keep_some s r a kept)
    have tb := tag_of_keeps s r' b (keep_some s r' b kept')
    obtain rfl := eq_of_key_eq _ _ s.valid.1.2.1.distinct r r' hr hr' (ta ▸ tb ▸ same)
    exact Option.some.inj (kept.symm.trans kept')
  · exact absurd ⟨w, hw, same.symm.trans (tag_of_keeps s r a (keep_some s r a kept))⟩ unseen.2
  · exact absurd ⟨v, hv, same.trans (tag_of_keeps s r' b (keep_some s r' b kept'))⟩ unseen'.2
  · rw [eq_of_key_eq _ _ s.valid.2.1.2.1.distinct v w hv hw same]

end UnitMemory

open UnitMemory in
theorem «R11-R3» : ∀ s : Step, IsOthers s (otherUnits s) := by
  intro s
  refine ⟨ascending_collect _ _, fun u hu => ?_, fun v hv foreign alive => ?_, fun r hr unseen stays => ?_⟩
  · rcases (mem_otherParts s u).mp (mem_of_mem_collect _ _ _ hu) with
      ⟨r, hr, unseen, kept⟩ | ⟨v, hv, ⟨foreign, alive⟩, rfl⟩
    · have keeps := keep_some s r u kept
      have tag := tag_of_keeps s r u keeps
      rw [tag]
      exact ⟨unseen.1, .inr ⟨unseen.2, r, hr, rfl, keeps⟩⟩
    · exact ⟨alive, .inl ⟨v, hv, foreign, rfl⟩⟩
  · exact mem_collect _ _ (distinct_otherParts s) _
      ((mem_otherParts s _).mpr (.inr ⟨v, hv, ⟨foreign, alive⟩, rfl⟩))
  · obtain ⟨u, kept⟩ := exists_keep s r stays
    exact ⟨u, mem_collect _ _ (distinct_otherParts s) _ ((mem_otherParts s _).mpr (.inl ⟨r, hr, unseen, kept⟩)),
      tag_of_keeps s r u (keep_some s r u kept)⟩
